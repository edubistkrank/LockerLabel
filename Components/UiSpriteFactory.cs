using UnityEngine;

namespace LockerLabel.Components;

internal static class UiSpriteFactory
{
    internal static Sprite CreateRoundedSprite(
        int width,
        int height,
        float radius,
        float borderThickness,
        Color fillColor,
        Color borderColor,
        int supersample = 1,
        float aa = 1f,
        FilterMode filterMode = FilterMode.Bilinear)
    {
        int scale = Mathf.Max(1, supersample);
        int w = Mathf.Max(4, width) * scale;
        int h = Mathf.Max(4, height) * scale;
        float r = Mathf.Clamp(radius * scale, 1f, Mathf.Min(w, h) * 0.5f);
        float border = Mathf.Clamp(borderThickness * scale, 0f, r);

        Texture2D texture = new(w, h, TextureFormat.ARGB32, false)
        {
            filterMode = filterMode,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new((x + 0.5f) - (w * 0.5f), (y + 0.5f) - (h * 0.5f));
                Vector2 outerHalf = new((w * 0.5f) - 0.5f, (h * 0.5f) - 0.5f);
                Vector2 innerHalf = new(Mathf.Max(1f, outerHalf.x - border), Mathf.Max(1f, outerHalf.y - border));

                float outerDist = SignedDistanceRoundedRect(p, outerHalf, r);
                float outerCoverage = Mathf.Clamp01((aa - outerDist) / aa);
                float innerCoverage;
                float borderCoverage;

                if (border <= 0f)
                {
                    innerCoverage = outerCoverage;
                    borderCoverage = 0f;
                }
                else
                {
                    float innerDist = SignedDistanceRoundedRect(p, innerHalf, Mathf.Max(1f, r - border));
                    innerCoverage = Mathf.Clamp01((aa - innerDist) / aa);
                    borderCoverage = Mathf.Clamp01(outerCoverage - innerCoverage);
                }

                Color color = Color.clear;
                if (borderCoverage > 0f)
                {
                    color = Color.Lerp(color, borderColor, borderCoverage);
                }

                if (innerCoverage > 0f)
                {
                    color = Color.Lerp(color, fillColor, innerCoverage);
                }

                pixels[(y * w) + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f * scale);
    }

    private static float SignedDistanceRoundedRect(Vector2 p, Vector2 halfExtents, float radius)
    {
        float rx = Mathf.Max(1f, halfExtents.x - radius);
        float ry = Mathf.Max(1f, halfExtents.y - radius);
        Vector2 q = new(Mathf.Abs(p.x), Mathf.Abs(p.y));
        q -= new Vector2(rx, ry);
        Vector2 outside = new(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        float outsideLen = outside.magnitude;
        float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        return outsideLen + inside - radius;
    }
}
