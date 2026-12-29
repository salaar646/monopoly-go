using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitekiln
{
    /// <summary>Thin Unity host. Keep device storage, safe-area mapping and input outside the rules.</summary>
    public sealed class KitekilnPlayer : MonoBehaviour, ICanvas
    {
        private const string SaveKey = "kitekiln.practice.v1";
        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        private GameScreen screen;
        private float scale, left, top;
        private GUIStyle label;
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            Input.simulateMouseWithTouches = false;
            var game = new GameSession(Load(), new System.Random(), new PvPManager());
            game.Checkpoint += state =>
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
                PlayerPrefs.Save();
            };
            screen = new GameScreen(game);
            foreach (string name in new[] { "sky", "kite", "shards", "prism", "ward", "breeze", "atlas", "gust", "cargo", "dock", "tools" })
                textures[name] = Resources.Load<Texture2D>(name);
            Layout();
        }

        private static Profile Load()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return new Profile();
            try
            {
                var data = JsonUtility.FromJson<Profile>(PlayerPrefs.GetString(SaveKey));
                if (data != null && data.IsValid()) return data;
            }
            catch (ArgumentException) { /* Old or truncated practice save. */ }
            Debug.LogWarning("Could not load local practice progress. Starting a new island.");
            return new Profile();
        }

        private void Layout()
        {
            Rect area = Screen.safeArea;
            scale = Mathf.Min(area.width / 390f, area.height / 780f);
            left = area.center.x - scale * 195;
            top = Screen.height - area.center.y - scale * 390;
        }

        private void Update()
        {
            Layout();
            long now = Now;
            screen.Game.Tick(Time.unscaledDeltaTime, now);
            if (scale <= 0) return;
            Vector2 p;
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase != TouchPhase.Ended) return;
                p = touch.position;
            }
            else if (Input.GetMouseButtonUp(0)) p = Input.mousePosition;
            else return;
            screen.Tap((p.x - left) / scale, (Screen.height - p.y - top) / scale, now);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || scale <= 0) return;
            if (label == null)
                label = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                    padding = new RectOffset(), clipping = TextClipping.Overflow, wordWrap = false
                };
            GUI.DrawTexture(Bounds(0, 0, 390, 780), textures["sky"]);
            screen.Draw(this, Now);
        }

        private Rect Bounds(float x, float y, float w, float h) =>
            new Rect(left + x * scale, top + y * scale, w * scale, h * scale);

        private Color Paint(string value)
        {
            if (!colors.TryGetValue(value, out var color))
            {
                ColorUtility.TryParseHtmlString(value, out color);
                colors[value] = color;
            }
            return color;
        }

        public void Box(float x, float y, float w, float h, float radius, string color) =>
            GUI.DrawTexture(Bounds(x, y, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0, Paint(color), 0, radius * scale);

        public void Icon(float x, float y, float size, string asset) =>
            GUI.DrawTexture(Bounds(x - size / 2, y - size / 2, size, size), textures[asset]);

        public void Text(float x, float y, int size, string color, string text)
        {
            label.normal.textColor = Paint(color);
            label.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * scale));
            GUI.Label(Bounds(x - 195, y - size, 390, 2 * size), text, label);
        }
    }
}
