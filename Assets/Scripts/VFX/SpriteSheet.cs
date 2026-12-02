using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cuts a sprite-sheet texture into a regular grid of frames at runtime (left-to-right, top-to-bottom),
/// without touching the texture's import settings. Results are cached.
/// </summary>
public static class SpriteSheet
{
    private static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

    public static Sprite[] Grid(Texture2D texture, int columns, int rows, float pixelsPerUnit, Vector2 pivot)
    {
        if (texture == null || columns <= 0 || rows <= 0) return new Sprite[0];
        string key = texture.GetInstanceID() + "_" + columns + "x" + rows + "_" + pixelsPerUnit + "_" + pivot;
        if (cache.TryGetValue(key, out Sprite[] cached) && cached.Length > 0 && cached[0] != null) return cached;

        int w = texture.width / columns, h = texture.height / rows;
        var frames = new Sprite[columns * rows];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                var rect = new Rect(c * w, texture.height - (r + 1) * h, w, h);
                Sprite s = Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
                s.name = texture.name + "_f" + (r * columns + c);
                frames[r * columns + c] = s;
            }
        cache[key] = frames;
        return frames;
    }
}
