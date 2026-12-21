using UnityEngine;

internal sealed class BeatRushTitle
{
    private const string Title = "BEAT RUSH";
    private const float RevealTime = 2f;
    private const float BeatDuration = .5f;
    private const float LetterInterval = .25f;
    private const int FragmentCount = 42;
    private static readonly Color Background = new Color(.025f, .04f, .085f);
    private static readonly Color Mint = new Color(.47f, 1, .78f);
    private static readonly Color Violet = new Color(.76f, .44f, 1);
    private static readonly Color Lavender = new Color(.91f, .78f, 1);
    private static readonly Vector2 LogoCenter = new Vector2(500, 262);
    private readonly Texture2D ring = MakeCircleTexture("Title burst ring", .9f);
    private readonly Texture2D disc = MakeCircleTexture("Title burst glow", 0);
    private GUIStyle letterStyle;
    private GUIStyle promptStyle;
    private string[] letters;
    private float[] letterCenters;
    private float[] letterWidths;

    public static float[] CreateMusic(int rate)
    {
        const int steps = 32;
        int stepSamples = rate / 4;
        var data = new float[steps * stepSamples];
        float[] melody = { 110, 165, 220, 165, 147, 220, 294, 220, 110, 220, 330, 220, 147, 294, 220, 165 };
        for (int step = 0; step < steps; step++)
        {
            float note = melody[step % melody.Length];
            uint noiseState = unchecked((uint)(0x184c + step * 317));
            for (int j = 0; j < stepSamples; j++)
            {
                float t = (float)j / rate;
                float envelope = Mathf.Clamp01(j / 70f) * Mathf.Clamp01((stepSamples - 1 - j) / 100f);
                float lead = .13f * Mathf.Sin(2 * Mathf.PI * note * t) * Mathf.Exp(-13 * t);
                float harmonic = .045f * Mathf.Sin(2 * Mathf.PI * note * 2 * t) * Mathf.Exp(-20 * t);
                float kick = step % 2 == 0
                    ? .32f * Mathf.Sin(2 * Mathf.PI * (125 * t - 175 * t * t) ) * Mathf.Exp(-24 * t)
                    : 0;
                noiseState = unchecked(noiseState * 1664525u + 1013904223u);
                float noise = (noiseState >> 8) / 8388608f - 1;
                float tick = .06f * noise * Mathf.Exp(-75 * t);
                data[step * stepSamples + j] = (lead + harmonic + kick + tick) * envelope;
            }
        }

        // A bright chord and a short impact land exactly on the logo reveal.
        int burstSample = Mathf.RoundToInt(RevealTime * rate);
        int burstLength = (int)(rate * .42f);
        for (int j = 0; j < burstLength && burstSample + j < data.Length; j++)
        {
            float t = (float)j / rate;
            float chord = .12f * (Mathf.Sin(2 * Mathf.PI * 220 * t)
                + Mathf.Sin(2 * Mathf.PI * 330 * t)
                + Mathf.Sin(2 * Mathf.PI * 440 * t)) * Mathf.Exp(-8 * t);
            float impact = .4f * Mathf.Sin(2 * Mathf.PI * (100 * t - 100 * t * t)) * Mathf.Exp(-19 * t);
            float envelope = Mathf.Clamp01(j / 60f) * Mathf.Clamp01((burstLength - 1 - j) / 100f);
            data[burstSample + j] = Mathf.Clamp(data[burstSample + j] + (chord + impact) * envelope, -.98f, .98f);
        }
        return data;
    }

    public void Dispose()
    {
        Object.Destroy(ring);
        Object.Destroy(disc);
    }

    private void EnsureStyles()
    {
        if (letterStyle != null)
            return;

        letterStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 108,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Overflow
        };
        promptStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        letters = new string[8];
        letterCenters = new float[letters.Length];
        letterWidths = new float[letters.Length];
        float width = 0;
        int index = 0;
        foreach (char character in Title)
        {
            if (character == ' ')
            {
                width += 30;
                continue;
            }
            string letter = character.ToString();
            float letterWidth = letterStyle.CalcSize(new GUIContent(letter)).x - 4;
            letters[index] = letter;
            letterWidths[index] = letterWidth;
            letterCenters[index] = width + letterWidth / 2;
            width += letterWidth + 2;
            index++;
        }

        for (int i = 0; i < letters.Length; i++)
            letterCenters[i] += LogoCenter.x - width / 2;
    }

    private static float Pulse(float elapsed)
    {
        return Mathf.Exp(-Mathf.Repeat(elapsed, BeatDuration) * 12);
    }

    private static float LetterProgress(float elapsed, int index)
    {
        return Mathf.Clamp01((elapsed - index * LetterInterval) / LetterInterval);
    }

    private static float Pop(float progress)
    {
        float remaining = progress - 1;
        return 1 + 2.6f * remaining * remaining * remaining + 1.6f * remaining * remaining;
    }

    public void Draw(float elapsed)
    {
        EnsureStyles();
        elapsed = Mathf.Max(0, elapsed);
        Color previous = GUI.color;
        float pulse = Pulse(elapsed);
        DrawBackground(pulse);

        if (elapsed >= RevealTime)
            DrawBurst(elapsed - RevealTime);

        for (int i = 0; i < letters.Length; i++)
        {
            float progress = LetterProgress(elapsed, i);
            if (progress <= 0)
                continue;

            float pop = Pop(progress);
            float bounce = Mathf.Sin(elapsed * Mathf.PI * 4 - i * .55f);
            float amplitude = elapsed < RevealTime ? 15 : 2.5f;
            float reveal = Mathf.Max(0, elapsed - RevealTime);
            float titlePop = elapsed >= RevealTime ? .18f * Mathf.Exp(-reveal * 6) : 0;
            float side = i < 4 ? -1 : 1;
            Vector2 center = new Vector2(
                LogoCenter.x + (letterCenters[i] - LogoCenter.x) * (1 + titlePop)
                    + side * (1 - progress) * 35,
                LogoCenter.y + (i % 2 == 0 ? -1 : 1) * (1 - progress) * 74 + bounce * amplitude * pulse);
            float size = Mathf.Max(.05f, pop) * (1 + .045f * pulse + titlePop);
            float rotation = elapsed < RevealTime ? bounce * 7 * (1 - progress + .2f) : 0;
            Color color = i < 4 ? Mint : Violet;
            if (reveal < .12f && elapsed >= RevealTime)
                color = Color.Lerp(color, Color.white, 1 - reveal / .12f);
            Color shadow = new Color(color.r * .17f, color.g * .21f, color.b * .25f, 1);
            DrawLetter(letters[i], center + new Vector2(2, 7), letterWidths[i], size, rotation, shadow);
            DrawLetter(letters[i], center, letterWidths[i], size, rotation, color);
        }

        float promptFade = Mathf.Clamp01((elapsed - RevealTime - .18f) / .35f);
        if (promptFade > 0)
        {
            Color color = Color.Lerp(new Color(.64f, .72f, .85f), Color.white, pulse * .28f);
            color.a = promptFade;
            GUI.color = color;
            GUI.Label(new Rect(0, 385, 1000, 45), "ENTER TO START", promptStyle);
        }
        GUI.color = previous;
    }

    private void DrawBackground(float pulse)
    {
        DrawBox(new Rect(0, 0, 1000, 560), Background);
        Color grid = new Color(.07f, .105f, .17f);
        for (int i = 0; i < 1000; i += 40)
        {
            DrawBox(new Rect(i, 0, 1, 560), grid);
            if (i < 560)
                DrawBox(new Rect(0, i, 1000, 1), grid);
        }
        DrawCircle(ring, LogoCenter, 157 + pulse * 5, new Color(Mint.r, Mint.g, Mint.b, .075f));
        DrawCircle(ring, LogoCenter, 210 + pulse * 9, new Color(Violet.r, Violet.g, Violet.b, .09f));
        DrawBox(new Rect(240, 350, 520, 2), new Color(.25f, .3f, .47f, .42f));
        float travel = 48 + 210 * pulse;
        DrawBox(new Rect(500 - travel / 2, 350, travel, 2), new Color(Mint.r, Mint.g, Mint.b, .35f + pulse * .25f));
    }

    private void DrawLetter(string letter, Vector2 center, float width, float scale, float angle, Color color)
    {
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * Matrix4x4.TRS(center, Quaternion.Euler(0, 0, angle), Vector3.one * scale)
            * Matrix4x4.Translate(-center);
        GUI.color = color;
        GUI.Label(new Rect(center.x - width / 2, center.y - 76, width, 152), letter, letterStyle);
        GUI.matrix = previous;
    }

    private void DrawBurst(float elapsed)
    {
        if (elapsed >= .9f)
            return;

        float fade = 1 - elapsed / .9f;
        float radius = 34 + 275 * (1 - Mathf.Exp(-5 * elapsed));
        DrawCircle(disc, LogoCenter, radius * .68f, new Color(Mint.r, Mint.g, Mint.b, .13f * fade * fade));
        DrawCircle(ring, LogoCenter, radius, new Color(Mint.r, Mint.g, Mint.b, .85f * fade * fade));
        DrawCircle(ring, LogoCenter, radius * .78f, new Color(Violet.r, Violet.g, Violet.b, .65f * fade));

        Matrix4x4 previous = GUI.matrix;
        for (int i = 0; i < FragmentCount; i++)
        {
            float angle = (i * 137.508f + 18) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float speed = 130 + (i * 97 % 260);
            float distance = 26 + speed * (1 - Mathf.Exp(-3 * elapsed)) / 3;
            Vector2 point = LogoCenter + Vector2.Scale(direction * distance, new Vector2(1.6f, .9f));
            float size = (5 + i * 47 % 15) * fade;
            float rotation = i * 31 + elapsed * (i % 2 == 0 ? 290 : -250);
            Color color = i % 5 == 0 ? Color.white : i % 2 == 0 ? Mint : Lavender;
            color.a = fade * fade;
            GUI.matrix = previous * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, rotation), Vector3.one)
                * Matrix4x4.Translate(-point);
            DrawBox(new Rect(point.x - size / 2, point.y - size / 2, size, size * (i % 3 == 0 ? 2.2f : 1)), color);
        }
        GUI.matrix = previous;
    }

    private static void DrawBox(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    private static void DrawCircle(Texture2D texture, Vector2 center, float radius, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), texture);
    }

    private static Texture2D MakeCircleTexture(string name, float innerRadius)
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1;
                float dy = (y + .5f) / size * 2 - 1;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float distance = innerRadius > 0 ? Mathf.Min(.99f - radius, radius - innerRadius) : .99f - radius;
                float alpha = Mathf.Clamp01(distance * size / 2 + .5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
