using System.Collections.Generic;
using SuikaScripts;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        enum Motion { Spark, Ring, Popup, Dust }

        sealed class Effect
        {
            public Motion Kind;
            public VisualElement Element;
            public Vector2 Position, Velocity;
            public float Age, Life;
        }

        const int SparkLimit = 90, RingLimit = 10, PopupLimit = 14, DustLimit = 360;
        float sprayLeft;
        readonly List<Effect> effects = new();
        VisualElement effectLayer;
        float shake;

        void ResetEffects() {
            effects.Clear();
            effectLayer = null;
            gainText = null;
            shake = 0;
            sprayLeft = 0;
        }

        void BuildEffects() {
            effectLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(effectLayer, 0, 0, Width, Height);
            frame.Add(effectLayer);
            tickers.Add(AdvanceEffects);
        }

        Effect Spawn(Motion kind, int limit, Vector2 position, Vector2 velocity, float life) {
            if (kind != Motion.Popup) {
                if (Access.ParticleLevel == Access.Particles.Off) return null;
                if (Access.ParticleLevel == Access.Particles.Few) limit = Mathf.Max(1, limit / 5);
            }
            Effect effect = null;
            int count = 0;
            foreach (var candidate in effects) {
                if (candidate.Kind != kind) continue;
                count++;
                if (candidate.Age < candidate.Life) continue;
                effect = candidate;
                break;
            }
            if (effect == null) {
                if (count >= limit) return null;
                effect = new Effect { Kind = kind, Element = CreateElement(kind) };
                effects.Add(effect);
                effectLayer.Add(effect.Element);
            }
            effect.Position = position;
            effect.Velocity = velocity;
            effect.Age = 0;
            effect.Life = life;
            if (kind == Motion.Dust) {
                effect.Element.style.backgroundColor = Random.value < 0.5f ? Spray : Color.white;
                effect.Element.style.rotate = new Rotate(45);
            }
            if (kind == Motion.Spark) {
                int ink = Random.Range(0, 3);
                effect.Element.style.backgroundColor = ink == 0 ? Gold : ink == 1 ? Spray : Hot;
                effect.Element.style.rotate = new Rotate(Random.Range(0f, 180f));
            }
            // Reset pooled effects immediately, before the next animation tick.
            effect.Element.style.translate = new Translate(position.x, position.y);
            effect.Element.style.scale = new Scale(Vector3.one * .45f);
            effect.Element.style.opacity = 1;
            effect.Element.visible = true;
            return effect;
        }

        static VisualElement CreateElement(Motion kind) {
            VisualElement element;
            if (kind == Motion.Popup) {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                Marker(label);
                label.style.rotate = new Rotate(-9);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                Outline(label, 3, Brown);
                Box(label, -140, -40, 280, 80);
                element = label;
            }
            else if (kind == Motion.Ring) {
                element = Shape(Color.clear, 50);
                Border(element, 7, Cream);
                Box(element, -50, -50, 100, 100);
            }
            else if (kind == Motion.Dust) {
                element = Shape(Color.white, 1);
                Box(element, -5, -5, 10, 10);
            }
            else {
                element = Shape(Gold, 1);
                Border(element, 1, Brown);
                Box(element, -4, -9, 8, 18);
            }
            element.usageHints = UsageHints.DynamicTransform;
            return element;
        }

        void AdvanceEffects() {
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (var effect in effects) {
                if (effect.Age >= effect.Life) continue;
                effect.Age += step;
                if (effect.Age >= effect.Life) {
                    effect.Element.visible = false;
                    continue;
                }
                float t = effect.Age / effect.Life;
                if (effect.Kind == Motion.Spark) effect.Velocity.y += 900 * step;
                if (effect.Kind == Motion.Dust) effect.Velocity.y += 320 * step;
                if (Access.Motion || effect.Kind != Motion.Popup) effect.Position += effect.Velocity * step;
                float zoom = effect.Kind switch {
                    Motion.Ring => 0.4f + 1.1f * t,
                    Motion.Popup => Access.Motion ? .45f + .55f * Overshoot(t * 4) : 1,
                    _ => 1 - 0.6f * t
                };
                var style = effect.Element.style;
                style.translate = new Translate(effect.Position.x, effect.Position.y);
                style.scale = new Scale(new Vector3(zoom, zoom, 1));
                style.opacity = Mathf.Clamp01((1 - t) * 2.5f);
            }
            if (field == null || shake <= 0) return;
            shake = Mathf.Max(0, shake - step * 24);
            float jolt = Access.Shake ? shake : 0;
            field.style.translate = new Translate(Random.Range(-jolt, jolt), Random.Range(-jolt, jolt));
        }

        void Combo(int chain, Vector2 spot) {
            var effect = Spawn(Motion.Popup, PopupLimit, spot, new Vector2(0, -78), 1.05f);
            if (effect?.Element is not Label label) return;
            label.BringToFront();
            label.text = L.F("play.combo", chain);
            Access.Size(label, 34);
            label.style.color = chain >= 3 ? Gold : Spray;
        }

        void Shout(string text, float y, Color color) {
            var effect = Spawn(Motion.Popup, PopupLimit, new Vector2(Width / 2, y), new Vector2(0, -30), 1.6f);
            if (effect?.Element is not Label label) return;
            label.BringToFront();
            label.text = text;
            Access.Size(label, 52);
            label.style.color = color;
        }

        void Dust(Vector2 position, int count, float speed) {
            for (int i = 0; i < count; i++)
                Spawn(Motion.Dust, DustLimit, position, Random.insideUnitCircle * speed, Random.Range(0.7f, 1.6f));
        }

        void Burst(Vector2 position, int count, float speed) {
            for (int i = 0; i < count; i++) {
                float angle = Random.Range(0f, Mathf.PI * 2);
                var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - 0.6f) * (speed * Random.Range(0.5f, 1f));
                Spawn(Motion.Spark, SparkLimit, position, velocity, Random.Range(0.45f, 0.8f));
            }
        }

        public void Merge(VaultFx merge) {
            if (effectLayer == null) return;
            var spot = ToFrame(merge.Position.x, merge.Position.y);
            // The printed hits and ghosts are bright, moving particles too.
            var prints = Access.Flashing && Access.ParticleLevel == Access.Particles.Full ? stage : null;
            if (merge.Kind is VaultFxKind.Wombo or VaultFxKind.Wazoo) Haptics.Heavy();
            else if (merge.Chain > 1 || merge.Tier >= 4) Haptics.Medium();
            else Haptics.Light();
            switch (merge.Kind) {
                case VaultFxKind.Wombo:
                    TapeShout(L.T("play.womboTape"), 360, Gold);
                    Shout(L.T("play.wombo"), 360, Cream);
                    prints?.Slam(1, spot);
                    shake = 9;
                    return;
                case VaultFxKind.Wazoo:
                    TapeShout(L.T("play.wazooTape"), 420, Spray);
                    Shout(L.T("play.wazoo"), 420, Cream);
                    prints?.Slam(1.3f, new Vector2(Width / 2, 600));
                    prints?.Chain(5, new Vector2(Width / 2, 600));
                    for (int i = 0; i < 160; i++)
                        Dust(new Vector2(Random.Range(0, Width), Random.Range(200, Floor)), 1, 180);
                    shake = 14;
                    return;
                case VaultFxKind.Popped:
                    Dust(spot, 8 + merge.Tier * 5, 220);
                    prints?.Hit(merge.Tier, spot, sizes[merge.Tier] * Unit);
                    return;
            }
            Burst(spot, 6 + merge.Tier * 4, 200 + merge.Tier * 60);
            Spawn(Motion.Ring, RingLimit, spot, Vector2.zero, 0.3f);
            // The merge has already become the next tier. The top tier bursts, so it echoes itself.
            int echo = Mathf.Min(merge.Tier + 1, sizes.Length - 1);
            prints?.Hit(echo, spot, sizes[echo] * Unit);
            if (merge.Chain > 1) {
                Combo(merge.Chain, spot);
                prints?.Chain(merge.Chain, spot);
                prints?.Slam(.22f * Mathf.Min(merge.Chain, 4), spot);
            }
            if (merge.Tier >= 4) {
                shake = 9;
                prints?.Slam(.7f, spot);
            }
        }

        void Celebrate() {
            for (int i = 0; i < 60; i++)
                Spawn(Motion.Spark, SparkLimit, new Vector2(Random.Range(40, Width - 40), Random.Range(-60, 60)),
                    new Vector2(Random.Range(-60, 60), Random.Range(-200, 200)), Random.Range(1.2f, 1.7f));
        }
    }
}
