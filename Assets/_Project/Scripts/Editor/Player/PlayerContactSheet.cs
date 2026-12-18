using System.IO;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Player
{
    /// <summary>
    /// Generates 4x nearest-neighbour contact sheets with a 40% onion-skin overlay cell
    /// at <c>Logs/preview/player/&lt;State&gt;.png</c> for every sequence in <see cref="PlayerArtLayout"/>.
    /// On attack sequences, draws the configured hitbox as a 1 px red outline on the hit frame (frame 2)
    /// and adds a second row with the corresponding slash FX laid over the frames at 50%.
    /// </summary>
    public static class PlayerContactSheet
    {
        private const int Scale = 4;
        private const int DividerWidth = 2;
        private const float OnionSkinAlpha = 0.40f;
        private const float SlashOverlayAlpha = 0.50f;
        private static readonly Color32 s_background = new(128, 128, 128, 255);
        private static readonly Color32 s_divider = new(64, 64, 64, 255);
        private static readonly Color32 s_hitboxRed = new(240, 32, 32, 255);

        /// <summary>
        /// Writes a contact sheet for every player sequence under <c>Logs/preview/player/</c>.
        /// </summary>
        [MenuItem("Tools/Where Are U/Write Player Contact Sheets")]
        public static void Write()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var outputDir = Path.Combine(projectRoot, "Logs", "preview", "player");
            Directory.CreateDirectory(outputDir);

            var combatConfig = AssetDatabase.LoadAssetAtPath<PlayerCombatConfig>(PlayerArtLayout.CombatConfigAssetPath);
            var sequences = PlayerArtLayout.Sequences;
            var written = 0;

            for (var i = 0; i < sequences.Count; i++)
            {
                var seq = sequences[i];
                var frames = LoadSequencePixels(projectRoot, seq);
                if (frames == null)
                {
                    continue;
                }

                var hasHitbox = TryGetHitboxSpec(combatConfig, seq.Clip, out var hitboxOffset, out var hitboxSize);
                var slashFrames = TryLoadSlashFrames(projectRoot, seq.Clip, seq.Width, seq.Height);

                var sheetPng = BuildContactSheetPng(
                    frames,
                    seq.Width,
                    seq.Height,
                    hasHitbox,
                    hitboxOffset,
                    hitboxSize,
                    slashFrames);
                var outPath = Path.Combine(outputDir, $"{seq.StateName}.png");
                File.WriteAllBytes(outPath, sheetPng);
                written++;
            }

            Log.Info($"[PlayerContactSheet] Wrote {written} player contact sheet(s) to '{outputDir}'.");
        }

        private static bool TryGetHitboxSpec(
            PlayerCombatConfig config,
            PlayerClip clip,
            out Vector2 offset,
            out Vector2 size)
        {
            if (config == null)
            {
                offset = default;
                size = default;
                return false;
            }

            switch (clip)
            {
                case PlayerClip.Attack1:
                    offset = config.Attack1.HitboxOffset;
                    size = config.Attack1.HitboxSize;
                    return true;
                case PlayerClip.Attack2:
                    offset = config.Attack2.HitboxOffset;
                    size = config.Attack2.HitboxSize;
                    return true;
                case PlayerClip.Attack3:
                    offset = config.Attack3.HitboxOffset;
                    size = config.Attack3.HitboxSize;
                    return true;
                case PlayerClip.AirAttack:
                    offset = config.AirAttack.HitboxOffset;
                    size = config.AirAttack.HitboxSize;
                    return true;
                default:
                    offset = default;
                    size = default;
                    return false;
            }
        }

        private static Color32[][] TryLoadSlashFrames(string projectRoot, PlayerClip clip, int expectedW, int expectedH)
        {
            var slashKey = clip switch
            {
                PlayerClip.Attack1 => "Slash1",
                PlayerClip.Attack2 => "Slash2",
                PlayerClip.Attack3 => "Slash3",
                PlayerClip.AirAttack => "SlashAir",
                _ => null,
            };

            if (slashKey == null)
            {
                return null;
            }

            var paths = PlayerArtLayout.GetSlashFxAssetPaths(slashKey);
            var frames = new Color32[paths.Length][];
            for (var i = 0; i < paths.Length; i++)
            {
                var fullPath = Path.Combine(projectRoot, paths[i]);
                if (!File.Exists(fullPath))
                {
                    return null;
                }

                var pixels = LoadPngPixels(fullPath, expectedW, expectedH);
                if (pixels == null)
                {
                    return null;
                }

                frames[i] = pixels;
            }

            return frames;
        }

        private static Color32[][] LoadSequencePixels(string projectRoot, PlayerArtLayout.SequenceSpec seq)
        {
            var frames = new Color32[seq.FrameCount][];
            for (var f = 0; f < seq.FrameCount; f++)
            {
                var fullPath = Path.Combine(projectRoot, seq.GetFrameAssetPath(f));
                if (!File.Exists(fullPath))
                {
                    return null;
                }

                var pixels = LoadPngPixels(fullPath, seq.Width, seq.Height);
                if (pixels == null)
                {
                    return null;
                }

                frames[f] = pixels;
            }

            return frames;
        }

        private static Color32[] LoadPngPixels(string fullPath, int expectedW, int expectedH)
        {
            var bytes = File.ReadAllBytes(fullPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            try
            {
                if (!tex.LoadImage(bytes, markNonReadable: false) ||
                    tex.width != expectedW ||
                    tex.height != expectedH)
                {
                    return null;
                }

                return tex.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static byte[] BuildContactSheetPng(
            Color32[][] frames,
            int frameW,
            int frameH,
            bool hasHitbox,
            Vector2 hitboxOffset,
            Vector2 hitboxSize,
            Color32[][] slashFrames)
        {
            var cellW = frameW * Scale;
            var cellH = frameH * Scale;
            var cellCount = frames.Length + 1;
            var hasSlashRow = slashFrames != null && slashFrames.Length > 0;
            var totalW = cellCount * cellW + (cellCount - 1) * DividerWidth;
            var totalH = hasSlashRow ? cellH * 2 + DividerWidth : cellH;

            var canvas = new Color32[totalW * totalH];
            for (var i = 0; i < canvas.Length; i++)
            {
                canvas[i] = s_background;
            }

            // Vertical dividers
            for (var c = 1; c < cellCount; c++)
            {
                var divStartX = c * cellW + (c - 1) * DividerWidth;
                for (var y = 0; y < totalH; y++)
                {
                    var row = y * totalW;
                    for (var dx = 0; dx < DividerWidth; dx++)
                    {
                        canvas[row + divStartX + dx] = s_divider;
                    }
                }
            }

            // Horizontal divider between top row (frames) and bottom row (frames + 50% slash FX)
            var topRowY = hasSlashRow ? cellH + DividerWidth : 0;
            if (hasSlashRow)
            {
                for (var dy = 0; dy < DividerWidth; dy++)
                {
                    var row = (cellH + dy) * totalW;
                    for (var x = 0; x < totalW; x++)
                    {
                        canvas[row + x] = s_divider;
                    }
                }
            }

            // Top row: individual frames + onion skin
            for (var f = 0; f < frames.Length; f++)
            {
                var originX = f * (cellW + DividerWidth);
                BlitScaled(canvas, totalW, originX, topRowY, frames[f], frameW, frameH);

                if (hasHitbox && f == 1)
                {
                    DrawHitboxOutline(canvas, totalW, totalH, originX, topRowY, frameW, frameH, hitboxOffset, hitboxSize);
                }
            }

            var onion = ComposeOnion(frames, frameW, frameH);
            var onionOriginX = frames.Length * (cellW + DividerWidth);
            BlitScaled(canvas, totalW, onionOriginX, topRowY, onion, frameW, frameH);

            // Bottom row: frames with slash FX overlaid at 50% (frames 1..3 map to slash 0..2)
            if (hasSlashRow)
            {
                for (var f = 0; f < frames.Length; f++)
                {
                    var originX = f * (cellW + DividerWidth);
                    var combined = ClonePixels(frames[f]);
                    if (f >= 1)
                    {
                        var slashIdx = Mathf.Clamp(f - 1, 0, slashFrames.Length - 1);
                        BlendOverlay(combined, slashFrames[slashIdx], SlashOverlayAlpha);
                    }

                    BlitScaled(canvas, totalW, originX, 0, combined, frameW, frameH);

                    if (hasHitbox && f == 1)
                    {
                        DrawHitboxOutline(canvas, totalW, totalH, originX, 0, frameW, frameH, hitboxOffset, hitboxSize);
                    }
                }

                // Bottom-right cell: onion of frames + slash 0 overlay
                var slashOnion = ClonePixels(onion);
                BlendOverlay(slashOnion, slashFrames[0], SlashOverlayAlpha);
                BlitScaled(canvas, totalW, onionOriginX, 0, slashOnion, frameW, frameH);
            }

            var outTex = new Texture2D(totalW, totalH, TextureFormat.RGBA32, mipChain: false);
            try
            {
                outTex.SetPixels32(canvas);
                outTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                return outTex.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static void DrawHitboxOutline(
            Color32[] canvas,
            int canvasW,
            int canvasH,
            int cellOriginX,
            int cellOriginY,
            int frameW,
            int frameH,
            Vector2 offsetUnits,
            Vector2 sizeUnits)
        {
            // Feet sit at (frameW / 2, 0); player root sits 0.5 u (32 px) above feet.
            var ppu = PlayerArtLayout.PixelsPerUnit;
            var rootPxX = frameW * 0.5f;
            var rootPxY = 0.5f * ppu;

            var cx = rootPxX + offsetUnits.x * ppu;
            var cy = rootPxY + offsetUnits.y * ppu;
            var halfW = sizeUnits.x * 0.5f * ppu;
            var halfH = sizeUnits.y * 0.5f * ppu;

            var x0 = Mathf.Clamp(Mathf.RoundToInt((cx - halfW) * Scale), 0, frameW * Scale - 1);
            var x1 = Mathf.Clamp(Mathf.RoundToInt((cx + halfW) * Scale), 0, frameW * Scale - 1);
            var y0 = Mathf.Clamp(Mathf.RoundToInt((cy - halfH) * Scale), 0, frameH * Scale - 1);
            var y1 = Mathf.Clamp(Mathf.RoundToInt((cy + halfH) * Scale), 0, frameH * Scale - 1);

            for (var x = x0; x <= x1; x++)
            {
                SetCanvasPixel(canvas, canvasW, canvasH, cellOriginX + x, cellOriginY + y0, s_hitboxRed);
                SetCanvasPixel(canvas, canvasW, canvasH, cellOriginX + x, cellOriginY + y1, s_hitboxRed);
            }

            for (var y = y0; y <= y1; y++)
            {
                SetCanvasPixel(canvas, canvasW, canvasH, cellOriginX + x0, cellOriginY + y, s_hitboxRed);
                SetCanvasPixel(canvas, canvasW, canvasH, cellOriginX + x1, cellOriginY + y, s_hitboxRed);
            }
        }

        private static void SetCanvasPixel(Color32[] canvas, int w, int h, int x, int y, Color32 color)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
            {
                canvas[y * w + x] = color;
            }
        }

        private static Color32[] ComposeOnion(Color32[][] frames, int frameW, int frameH)
        {
            var onion = new Color32[frameW * frameH];
            for (var i = 0; i < onion.Length; i++)
            {
                onion[i] = s_background;
            }

            for (var f = 0; f < frames.Length; f++)
            {
                BlendOverlay(onion, frames[f], OnionSkinAlpha);
            }

            return onion;
        }

        private static Color32[] ClonePixels(Color32[] source)
        {
            var copy = new Color32[source.Length];
            System.Array.Copy(source, copy, source.Length);
            return copy;
        }

        private static void BlendOverlay(Color32[] target, Color32[] overlay, float alpha)
        {
            var invA = 1f - alpha;
            for (var i = 0; i < target.Length && i < overlay.Length; i++)
            {
                var c = overlay[i];
                if (c.a == 0)
                {
                    continue;
                }

                var dst = target[i].a == 0 ? s_background : target[i];
                target[i] = new Color32(
                    (byte)Mathf.RoundToInt(c.r * alpha + dst.r * invA),
                    (byte)Mathf.RoundToInt(c.g * alpha + dst.g * invA),
                    (byte)Mathf.RoundToInt(c.b * alpha + dst.b * invA),
                    255);
            }
        }

        private static void BlitScaled(
            Color32[] canvas,
            int canvasWidth,
            int originX,
            int originY,
            Color32[] frame,
            int frameW,
            int frameH)
        {
            for (var y = 0; y < frameH; y++)
            {
                var srcRow = y * frameW;
                for (var sy = 0; sy < Scale; sy++)
                {
                    var dstRow = (originY + y * Scale + sy) * canvasWidth + originX;
                    for (var x = 0; x < frameW; x++)
                    {
                        var pixel = frame[srcRow + x];
                        if (pixel.a == 0)
                        {
                            continue;
                        }

                        var dstX = dstRow + x * Scale;
                        for (var sx = 0; sx < Scale; sx++)
                        {
                            canvas[dstX + sx] = pixel;
                        }
                    }
                }
            }
        }
    }
}
