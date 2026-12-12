using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MayhemVR
{
    /// <summary>
    /// Small white icons drawn in code for the lobby buttons, so the menu can be read without
    /// English: a game pad/grid, people, a signal, a speaker, a target, play, a flag, arrows and so on.
    /// Textures are generated once and cached; the button tints them with its label colour.
    /// </summary>
    public static class MayhemIcons
    {
        public enum Kind
        {
            None, Grid, People, Signal, Speaker, Target, Play, Solo, Flag, Exit, Join,
            Key, Refresh, Back, Up, User, Globe, Lock, Mic, Music
        }

        static readonly Dictionary<Kind, Texture2D> cache = new Dictionary<Kind, Texture2D>();

        /// <summary>The icon texture (white on transparent), made on first use.</summary>
        public static Texture2D Get(Kind kind)
        {
            if (kind == Kind.None) return null;
            if (cache.TryGetValue(kind, out var texture) && texture != null) return texture;
            texture = Build(kind);
            cache[kind] = texture;
            return texture;
        }

        /// <summary>
        /// Adds the icon to the left of a button's label and shifts the label right, so the word and
        /// picture read as one control. Call with the Text returned by MayhemMultiplayer.Control.
        /// </summary>
        public static void Attach(Text label, Kind kind, float size)
        {
            if (label == null || kind == Kind.None) return;
            var parent = label.transform.parent;
            if (parent == null) return;
            var go = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            var labelRect = label.rectTransform;
            float width = labelRect.sizeDelta.x;
            rect.anchoredPosition = new Vector2(-width * .5f + size * .5f + 12f, 0f);
            var image = go.GetComponent<RawImage>();
            image.texture = Get(kind);
            image.color = new Color(.07f, .14f, .22f, 1f);
            image.raycastTarget = false;
            labelRect.sizeDelta = new Vector2(Mathf.Max(36f, width - size - 18f), labelRect.sizeDelta.y);
            labelRect.anchoredPosition = new Vector2(size * .5f + 6f, 0f);
        }

        static Texture2D Build(Kind kind)
        {
            var pixels = new Color32[64 * 64];
            switch (kind)
            {
                case Kind.Grid:
                    Paint(pixels, Rect(9, 9, 28, 28)); Paint(pixels, Rect(36, 9, 55, 28));
                    Paint(pixels, Rect(9, 36, 28, 55)); Paint(pixels, Rect(36, 36, 55, 55));
                    break;
                case Kind.People:
                    Paint(pixels, Disc(24, 45, 8)); Paint(pixels, Poly(14, 12, 34, 12, 31, 36, 17, 36));
                    Paint(pixels, Disc(46, 39, 6)); Paint(pixels, Poly(38, 10, 56, 10, 53, 31, 41, 31));
                    break;
                case Kind.Signal:
                    Paint(pixels, Disc(32, 15, 4.5f));
                    Paint(pixels, Arc(32, 15, 12, 3.2f, 30, 150));
                    Paint(pixels, Arc(32, 15, 22, 3.2f, 30, 150));
                    Paint(pixels, Arc(32, 15, 32, 3.2f, 30, 150));
                    break;
                case Kind.Speaker:
                    Paint(pixels, Rect(12, 25, 22, 39));
                    Paint(pixels, Poly(22, 32, 34, 18, 34, 46, 22, 32));
                    Paint(pixels, Arc(35, 32, 10, 3f, -48, 48));
                    Paint(pixels, Arc(35, 32, 18, 3f, -48, 48));
                    break;
                case Kind.Target:
                    Paint(pixels, Ring(32, 32, 19, 3f));
                    Paint(pixels, Ring(32, 32, 10, 3f));
                    Paint(pixels, Disc(32, 32, 3.5f));
                    Paint(pixels, Segment(32, 4, 32, 12, 2.4f)); Paint(pixels, Segment(32, 52, 32, 60, 2.4f));
                    Paint(pixels, Segment(4, 32, 12, 32, 2.4f)); Paint(pixels, Segment(52, 32, 60, 32, 2.4f));
                    break;
                case Kind.Play:
                    Paint(pixels, Poly(22, 12, 22, 52, 52, 32));
                    break;
                case Kind.Solo:
                case Kind.User:
                    Paint(pixels, Disc(32, 45, 9));
                    Paint(pixels, Poly(13, 11, 51, 11, 47, 35, 17, 35));
                    break;
                case Kind.Flag:
                    Paint(pixels, Segment(18, 8, 18, 56, 3.2f));
                    Paint(pixels, Rect(20, 38, 51, 55));
                    Erase(pixels, Rect(23, 41, 30, 48)); Erase(pixels, Rect(37, 41, 44, 48));
                    Erase(pixels, Rect(30, 48, 37, 55)); Erase(pixels, Rect(44, 48, 51, 55));
                    break;
                case Kind.Exit:
                    Paint(pixels, Segment(48, 32, 18, 32, 4f));
                    Paint(pixels, Poly(26, 15, 26, 49, 7, 32));
                    break;
                case Kind.Join:
                    Paint(pixels, Segment(16, 32, 46, 32, 4f));
                    Paint(pixels, Poly(38, 15, 38, 49, 57, 32));
                    break;
                case Kind.Key:
                    Paint(pixels, Ring(20, 42, 9, 4f));
                    Paint(pixels, Segment(26, 36, 47, 15, 4f));
                    Paint(pixels, Segment(42, 20, 49, 27, 3.2f));
                    Paint(pixels, Segment(48, 14, 54, 20, 3.2f));
                    break;
                case Kind.Refresh:
                    Paint(pixels, Arc(32, 32, 18, 3.6f, 50, 320));
                    Paint(pixels, Poly(33, 49, 47, 47, 44, 61));
                    break;
                case Kind.Back:
                    Paint(pixels, Segment(52, 32, 20, 32, 4f));
                    Paint(pixels, Poly(30, 16, 30, 48, 10, 32));
                    break;
                case Kind.Up:
                    Paint(pixels, Segment(32, 14, 32, 44, 4f));
                    Paint(pixels, Poly(16, 38, 48, 38, 32, 57));
                    break;
                case Kind.Globe:
                    Paint(pixels, Ring(32, 32, 20, 3f));
                    Paint(pixels, Segment(12, 32, 52, 32, 2.2f));
                    Paint(pixels, Ellipse(32, 32, 9, 20, 2.6f));
                    break;
                case Kind.Lock:
                    Paint(pixels, Rect(18, 10, 46, 35));
                    Paint(pixels, Arc(32, 37, 10, 3.4f, 0, 180));
                    Erase(pixels, Disc(32, 23, 3.5f));
                    break;
                case Kind.Mic:
                    Paint(pixels, Rect(25, 22, 39, 42));
                    Paint(pixels, Disc(32, 42, 7)); Paint(pixels, Disc(32, 22, 7));
                    Paint(pixels, Arc(32, 30, 15, 3f, 200, 340));
                    Paint(pixels, Segment(32, 10, 32, 17, 3f));
                    break;
                case Kind.Music:
                    Paint(pixels, Disc(20, 18, 7)); Paint(pixels, Disc(43, 24, 7));
                    Paint(pixels, Segment(26, 18, 26, 51, 4f));
                    Paint(pixels, Segment(49, 24, 49, 57, 4f));
                    Paint(pixels, Segment(26, 51, 49, 57, 4f));
                    break;
            }
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = "Lobby icon " + kind,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        // ---------------------------------------------------------------- drawing
        // Every icon is white; the UI tints it. Shapes are unioned with a 3x3 coverage sample so the
        // edges stay smooth even at 64 px.
        static void Paint(Color32[] pixels, Func<float, float, bool> inside)
        {
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (inside(x + (sx + .5f) / 3f, y + (sy + .5f) / 3f)) hits++;
                    if (hits == 0) continue;
                    int index = y * 64 + x;
                    byte alpha = (byte)Mathf.RoundToInt(hits / 9f * 255f);
                    if (alpha > pixels[index].a) pixels[index] = new Color32(255, 255, 255, alpha);
                }
        }

        static void Erase(Color32[] pixels, Func<float, float, bool> inside)
        {
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    if (inside(x + .5f, y + .5f)) pixels[y * 64 + x] = new Color32(255, 255, 255, 0);
        }

        static Func<float, float, bool> Rect(float x0, float y0, float x1, float y1) =>
            (x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        static Func<float, float, bool> Disc(float cx, float cy, float radius) =>
            (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius;

        static Func<float, float, bool> Ring(float cx, float cy, float radius, float thickness) =>
            (x, y) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius) <= thickness * .5f;

        static Func<float, float, bool> Ellipse(float cx, float cy, float rx, float ry, float thickness)
        {
            return (x, y) =>
            {
                float u = (x - cx) / Mathf.Max(.01f, rx), v = (y - cy) / Mathf.Max(.01f, ry);
                float d = Mathf.Sqrt(u * u + v * v);
                return Mathf.Abs(d - 1f) * Mathf.Min(rx, ry) <= thickness * .5f;
            };
        }

        static Func<float, float, bool> Segment(float x0, float y0, float x1, float y1, float thickness)
        {
            float dx = x1 - x0, dy = y1 - y0, length = dx * dx + dy * dy;
            return (x, y) =>
            {
                float t = length < .0001f ? 0f : Mathf.Clamp01(((x - x0) * dx + (y - y0) * dy) / length);
                float px = x0 + dx * t, py = y0 + dy * t;
                return (x - px) * (x - px) + (y - py) * (y - py) <= thickness * .5f * thickness * .5f;
            };
        }

        /// <summary>An arc from one angle to another (degrees, counter-clockwise).</summary>
        static Func<float, float, bool> Arc(float cx, float cy, float radius, float thickness, float from, float to)
        {
            float sweep = Mathf.Repeat(to - from, 360f);
            return (x, y) =>
            {
                float r = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (Mathf.Abs(r - radius) > thickness * .5f) return false;
                float angle = Mathf.Atan2(y - cy, x - cx) * Mathf.Rad2Deg;
                return Mathf.Repeat(angle - from, 360f) <= sweep;
            };
        }

        static Func<float, float, bool> Poly(params float[] coordinates)
        {
            int count = coordinates.Length / 2;
            var points = new Vector2[count];
            for (int i = 0; i < count; i++) points[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);
            return (x, y) =>
            {
                bool inside = false;
                for (int i = 0, j = count - 1; i < count; j = i++)
                {
                    var a = points[i];
                    var b = points[j];
                    if (a.y > y != b.y > y && x < (b.x - a.x) * (y - a.y) / Mathf.Max(.0001f, b.y - a.y) + a.x) inside = !inside;
                }
                return inside;
            };
        }
    }
}
