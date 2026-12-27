// Port of the site's pointer script and cursor rules
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NotaNova
{
    class NovaCursor : MonoBehaviour
    {
        Texture2D idle, blink, wink, press, current;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("NovaCursor").AddComponent<NovaCursor>();

        static Texture2D Load(string name) => Resources.Load<Texture2D>("NotaNova/cursor/" + name);

        AudioSource tick;
        AudioClip click;

        void MakeClick()
        {
            tick = gameObject.AddComponent<AudioSource>();
            var data = new float[1800];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(i * .19f) * Mathf.Exp(-i / 260f) * .6f;
            click = AudioClip.Create("tick", data.Length, 1, 44100, false);
            click.SetData(data, 0);
        }

        void Start() { MakeClick(); idle = Load("idle"); blink = Load("blink"); wink = Load("wink"); press = Load("press"); }

        void Update()
        {
            Texture2D next = null; // system pointer while a chart is running
            if (!Player.Playing)
            {
                bool button = false, field = false;
                var pointer = Pointer.current;
                Vector2 pointerPos = pointer != null ? pointer.position.ReadValue() : Vector2.zero;

                if (EventSystem.current != null && pointer != null)
                {
                    hits.Clear();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pointerPos }, hits);
                    if (hits.Count > 0)
                    {
                        var target = hits[0].gameObject.GetComponentInParent<Selectable>();
                        button = target is Button && target.interactable;
                        field = target is InputField;
                    }
                }

                bool isPressed = (Mouse.current != null && Mouse.current.leftButton.isPressed)
                              || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);

                if (!field)
                    if (button && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                        if (!Prefs.Muted) tick.PlayOneShot(click, PlayerPrefs.GetFloat("ui", .5f));
                    next = button ? (isPressed ? press : wink)
                         : Time.unscaledTime % 4.2f > 4.09f ? blink : idle;
            }
            Set(next);
        }

        void Set(Texture2D next)
        {
            if (next == current) return;
            current = next;
            Cursor.SetCursor(next, next == null ? Vector2.zero : new Vector2(2, 2), CursorMode.Auto);
        }

        void OnDisable() => Set(null);
    }
}