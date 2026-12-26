using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>
    /// Describes a screen to TalkBack and VoiceOver: every visible line of text and every button.
    /// The hierarchy is rebuilt when what is on screen changes.
    /// </summary>
    internal sealed class ScreenReader
    {
        readonly List<(VisualElement element, string label)> items = new();
        AccessibilityHierarchy hierarchy;
        int shown;
        float checkAt;

        public void Update(VisualElement root) {
            if (!AssistiveSupport.isScreenReaderEnabled || Time.unscaledTime < checkAt) return;
            checkAt = Time.unscaledTime + .5f;
            items.Clear();
            Collect(root);
            int signature = items.Count;
            foreach (var (element, label) in items)
                signature = signature * 31 + label.GetHashCode() + element.GetHashCode();
            if (hierarchy != null && signature == shown) return;
            shown = signature;
            hierarchy ??= new AccessibilityHierarchy();
            hierarchy.Clear();
            foreach (var (element, label) in items) {
                var node = hierarchy.AddNode(label);
                var target = element;
                node.frameGetter = () => Frame(root, target);
                if (element is VaultButton or VaultBox or Button) {
                    node.role = AccessibilityRole.Button;
                    node.state = element.enabledInHierarchy ? AccessibilityState.None : AccessibilityState.Disabled;
                    node.invoked += () => Press(target);
                }
                else node.role = AccessibilityRole.StaticText;
            }
            AssistiveSupport.activeHierarchy = hierarchy;
            AssistiveSupport.notificationDispatcher.SendScreenChanged();
        }

        static bool Press(VisualElement element) {
            if (!element.enabledInHierarchy || element.panel == null) return false;
            using var click = NavigationSubmitEvent.GetPooled();
            click.target = element;
            element.SendEvent(click);
            return true;
        }

        void Collect(VisualElement element) {
            if (element.resolvedStyle.display == DisplayStyle.None || !element.visible) return;
            if (element is Button) {
                var words = new List<string>();
                element.Query<TextElement>().ForEach(t => {
                    if (!string.IsNullOrWhiteSpace(t.text)) words.Add(t.text);
                });
                if (words.Count > 0) items.Add((element, string.Join(", ", words)));
                return;
            }
            if (element is TextElement { text: { Length: > 0 } text }) items.Add((element, text));
            foreach (var child in element.hierarchy.Children()) Collect(child);
        }

        static Rect Frame(VisualElement root, VisualElement element) {
            var bounds = element.worldBound;
            float scale = Screen.width / Mathf.Max(1, root.panel?.visualTree.worldBound.width ?? Screen.width);
            return new Rect(bounds.x * scale, bounds.y * scale, bounds.width * scale, bounds.height * scale);
        }
    }
}
