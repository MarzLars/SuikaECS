using System.Collections.Generic;
using SuikaScripts;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        enum Motion { Spark, Ring, Popup }

        sealed class Effect
        {
            public Motion Kind;
            public VisualElement Element;
            public Vector2 Position, Velocity;
            public float Age, Life;
        }

        const int SparkLimit = 90, RingLimit = 10, PopupLimit = 14;
        readonly List<Effect> effects = new();
        VisualElement effectLayer;
        float shake;

        void ResetEffects() {
            effects.Clear();
            effectLayer = null;
            shake = 0;
        }

        void BuildEffects() {
            effectLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(effectLayer, 0, 0, Width, Height);
            frame.Add(effectLayer);
            tickers.Add(AdvanceEffects);
        }

        Effect Spawn(Motion kind, int limit, Vector2 position, Vector2 velocity, float life) {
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
            effect.Element.visible = true;
            return effect;
        }

        static VisualElement CreateElement(Motion kind) {
            VisualElement element;
            if (kind == Motion.Popup) {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                Outline(label, 1.5f, Brown);
                Box(label, -150, -30, 300, 60);
                element = label;
            }
            else if (kind == Motion.Ring) {
                element = Shape(Color.clear, 50);
                Border(element, 7, Cream);
                Box(element, -50, -50, 100, 100);
            }
            else {
                element = Shape(Gold, 6);
                Border(element, 2, Amber);
                Box(element, -6, -6, 12, 12);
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
                effect.Position += effect.Velocity * step;
                float zoom = effect.Kind switch {
                    Motion.Ring => 0.4f + 1.1f * t,
                    Motion.Popup => Overshoot(t * 4),
                    _ => 1 - 0.6f * t
                };
                var style = effect.Element.style;
                style.translate = new Translate(effect.Position.x, effect.Position.y);
                style.scale = new Scale(new Vector3(zoom, zoom, 1));
                style.opacity = Mathf.Clamp01((1 - t) * 2.5f);
            }
            if (field == null || shake <= 0) return;
            shake = Mathf.Max(0, shake - step * 24);
            field.style.translate = new Translate(Random.Range(-shake, shake), Random.Range(-shake, shake));
        }

        void Popup(string value, int size, Color color, Vector2 position) {
            if (Spawn(Motion.Popup, PopupLimit, position, new Vector2(0, -52), 0.95f)?.Element is not Label label) return;
            label.text = value;
            label.style.fontSize = size;
            label.style.color = color;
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
            Burst(spot, 6 + merge.Tier * 4, 200 + merge.Tier * 60);
            Spawn(Motion.Ring, RingLimit, spot, Vector2.zero, 0.3f);
            Popup("+" + merge.Amount, 26 + merge.Tier * 3, Gold, spot);
            if (merge.Chain > 1) Popup($"COMBO x{merge.Chain}", 44, Cream, new Vector2(Width / 2, 330));
            if (merge.Tier >= 4) shake = 9;
        }

        void Celebrate() {
            for (int i = 0; i < 60; i++)
                Spawn(Motion.Spark, SparkLimit, new Vector2(Random.Range(40, Width - 40), Random.Range(-60, 60)),
                    new Vector2(Random.Range(-60, 60), Random.Range(-200, 200)), Random.Range(1.2f, 1.7f));
        }
    }
}
