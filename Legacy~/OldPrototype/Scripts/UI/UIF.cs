using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Vanlife
{
    public static class UIF
    {
        public static Font Font { get { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void Anchor(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
        }

        public static Image Img(Transform parent, string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, bool raycast = false)
        {
            RectTransform rt = NewRect(name, parent);
            Anchor(rt, aMin, aMax, oMin, oMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Txt(Transform parent, string name, string text, int size, TextAnchor align, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            RectTransform rt = NewRect(name, parent);
            Anchor(rt, aMin, aMax, oMin, oMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = c;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            return t;
        }

        public static Button Btn(Transform parent, string text, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, UnityAction onClick, int fontSize = 18)
        {
            RectTransform rt = NewRect("Btn", parent);
            Anchor(rt, aMin, aMax, oMin, oMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.22f, 0.27f, 0.32f, 0.96f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.8f, 0.9f, 1f);
            cb.pressedColor = new Color(0.6f, 0.7f, 0.8f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            Txt(rt, "Text", text, fontSize, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, new Vector2(2f, 1f), new Vector2(-2f, -1f));
            return b;
        }
    }
}
