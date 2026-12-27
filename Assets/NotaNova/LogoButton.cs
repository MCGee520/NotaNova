using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NotaNova
{
    // The top-left logo: the face when idle, an action icon with a pink ring when hovered
    class LogoButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        RawImage picture;
        Texture2D idle, hover;

        public static void Make(Transform parent, string idleName, string hoverName, Action click)
        {
            var img = new GameObject("logo", typeof(RawImage)).GetComponent<RawImage>();
            img.transform.SetParent(parent, false);
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(46, -15);
            r.sizeDelta = new Vector2(96, 96);
            var logo = img.gameObject.AddComponent<LogoButton>();
            logo.picture = img;
            logo.idle = Resources.Load<Texture2D>("NotaNova/ui/" + idleName);
            logo.hover = Resources.Load<Texture2D>("NotaNova/ui/" + hoverName);
            img.texture = logo.idle;
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        }

        public void OnPointerEnter(PointerEventData e) => picture.texture = hover;
        public void OnPointerExit(PointerEventData e) => picture.texture = idle;
        void OnDisable() { if (picture != null) picture.texture = idle; }
    }
}
