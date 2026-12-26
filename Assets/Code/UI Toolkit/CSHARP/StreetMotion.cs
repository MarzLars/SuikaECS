using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    // Entrances, stamps and tapes. Like the cuts in exmod, everything starts fast and settles by e^-x.
    internal sealed partial class VaultView
    {
        string shownPage;

        /// <summary>Sets the backdrop and slides the buttons in. Refreshing the same page stays quiet.</summary>
        void Arrive(string title, VaultSky.Scene look) {
            sky.Look = look;
            if (shownPage == title) return;
            shownPage = title;
            float start = -1;
            tickers.Add(() => {
                // Building a page can take a while. Count from the first frame that shows it.
                if (start < 0) start = Time.unscaledTime;
                float t = Time.unscaledTime - start;
                if (t > 1.2f || !Access.Motion) return;
                int index = 0;
                foreach (var item in frame.Children()) {
                    if (item is not VaultButton) continue;
                    float slide = t >= 1.1f ? 0 : 150 * Mathf.Exp(-9 * Mathf.Max(0, t - .03f * index));
                    item.style.translate = new Translate(index++ % 2 == 0 ? -slide : slide, 0);
                }
            });
        }

        /// <summary>A rubber stamp that slams onto the page.</summary>
        void Stamp(string word, float y, Color ink) {
            var stamp = new Label(word) { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Marker(stamp);
            Box(stamp, 155, y, 230, 62);
            Access.Size(stamp, 40);
            stamp.style.color = ink;
            stamp.style.unityTextAlign = TextAnchor.MiddleCenter;
            stamp.style.rotate = new Rotate(-8);
            Border(stamp, 5, ink);
            Round(stamp, 6);
            frame.Add(stamp);
            if (!Access.Motion) return;
            stamp.visible = false;
            float start = Time.unscaledTime + .3f;
            bool landed = false;
            tickers.Add(() => {
                float t = Time.unscaledTime - start;
                if (t < 0 || t > 1) return;
                stamp.visible = true;
                float scale = 1 + 2.2f * Mathf.Exp(-16 * t);
                stamp.style.scale = new Scale(new Vector3(scale, scale, 1));
                if (landed || t < .1f) return;
                landed = true;
                if (effectLayer != null) Burst(new Vector2(270, y + 31), 22, 330);
            });
        }

        void Tape(VisualElement parent, string words, float y, float height, float angle, Color paper, Color ink, float speed) {
            // Wider than the frame, so it also crosses the side areas of a landscape window.
            const float length = 2400;
            var tape = new StreetTape(words, length, height, paper, ink, speed);
            tape.style.left = (Width - length) / 2;
            tape.style.top = y;
            tape.style.rotate = new Rotate(angle);
            parent.Add(tape);
        }

        /// <summary>Two tapes slam across the board behind a shout, then snap shut.</summary>
        void TapeShout(string words, float y, Color paper) {
            if (!Access.Motion) return;
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(layer, 0, 0, Width, Height);
            effectLayer.Insert(0, layer);
            Tape(layer, words, y - 72, 34, -7, paper, Brown, 170);
            Tape(layer, words, y + 40, 34, -5, Brown, paper, -170);
            layer.style.transformOrigin = new TransformOrigin(Width / 2, y);
            float start = Time.unscaledTime;
            tickers.Add(() => {
                float t = Time.unscaledTime - start;
                if (layer.parent == null) return;
                if (t > 1.6f) { layer.RemoveFromHierarchy(); return; }
                float open = Mathf.Min(1 - Mathf.Exp(-14 * t), Mathf.Clamp01((1.6f - t) * 7));
                layer.style.scale = new Scale(new Vector3(1, open, 1));
            });
        }

        // The rise in cash since the last hit, sprayed next to the total.
        Label gainText;
        long gained;
        float gainedAt = -10;

        void BuildGain() {
            gained = 0;
            gainedAt = -10;
            gainText = new Label { pickingMode = PickingMode.Ignore };
            Marker(gainText);
            Box(gainText, 4, 84, 124, 44);
            Access.Size(gainText, 27);
            gainText.style.color = Spray;
            gainText.style.rotate = new Rotate(-9);
            gainText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Outline(gainText, 2, Brown);
            frame.Add(gainText);
        }

        void Gain(long amount) {
            float now = Time.unscaledTime;
            if (now - gainedAt > .9f) gained = 0;
            gained += amount;
            gainedAt = now;
            gainText.text = "+" + (cashButton == null ? gained.ToString("N0") : Cash(gained));
        }

        void AdvanceGain() {
            float t = Time.unscaledTime - gainedAt;
            gainText.visible = t < 1;
            if (!gainText.visible) return;
            float zoom = Access.Motion ? 1 + .5f * Mathf.Exp(-12 * t) : 1;
            gainText.style.scale = new Scale(new Vector3(zoom, zoom, 1));
            gainText.style.translate = new Translate(0, Access.Motion ? -10 * t : 0);
        }
    }
}
