using UnityEngine;

// A short, scrolling corridor between the title and the boss arena.
internal sealed class BeatRushApproach
{
    public const float RouteHeight = 1360;
    public const float Left = 300;
    public const float Right = 700;
    public const float ExitY = 90;
    public const float ArrivalDuration = .35f;
    public static readonly Vector2 StartPosition = new Vector2(500, RouteHeight - 80);
    public static readonly Vector2 ArenaEntrance = new Vector2(500, 480);
    private const float GateY = 96;
    private static readonly Color Deep = new Color(.025f, .04f, .085f);
    private static readonly Color Floor = new Color(.05f, .085f, .16f);
    private static readonly Color Mint = new Color(.47f, 1, .78f);
    private static readonly Color Violet = new Color(.7f, .34f, 1);
    private GUIStyle hintStyle;

    public static float CameraY(float playerY)
    {
        return Mathf.Clamp(playerY - 280, 0, RouteHeight - 560);
    }

    public static float GateProgress(float playerY)
    {
        return Mathf.SmoothStep(0, 1, Mathf.Clamp01((280 - playerY) / (280 - ExitY)));
    }

    public static bool HasReachedGate(Vector2 position)
    {
        return position.y <= ExitY && position.x >= Left && position.x <= Right;
    }

    public void Draw(Vector2 player, float time, bool arriving)
    {
        float camera = CameraY(player.y);
        float pulse = Mathf.Exp(-Mathf.Repeat(time, .5f) * 10);
        DrawBox(0, 0, 1000, 560, Deep);
        DrawBox(Left - 25, 0, Right - Left + 50, 560, new Color(.075f, .055f, .17f));
        DrawBox(Left, 0, Right - Left, 560, Floor);

        // Floor markings move with the camera, giving the passage real height.
        int firstRow = Mathf.FloorToInt(camera / 40) * 40;
        for (int worldY = firstRow; worldY <= camera + 560; worldY += 40)
        {
            float y = worldY - camera;
            DrawBox(Left, y, Right - Left, 1, new Color(.12f, .17f, .25f));
            DrawBox(0, y, Left - 34, 1, new Color(.05f, .075f, .13f));
            DrawBox(Right + 34, y, 1000 - Right - 34, 1, new Color(.05f, .075f, .13f));
        }
        for (int x = (int)Left + 40; x < Right; x += 40)
            DrawBox(x, 0, 1, 560, new Color(.09f, .135f, .23f));

        DrawBox(Left - 6, 0, 6, 560, new Color(Violet.r, Violet.g, Violet.b, .65f));
        DrawBox(Right, 0, 6, 560, new Color(Violet.r, Violet.g, Violet.b, .65f));
        DrawBox(Left + 17, 0, 2, 560, new Color(Mint.r, Mint.g, Mint.b, .32f + .2f * pulse));
        DrawBox(Right - 19, 0, 2, 560, new Color(Mint.r, Mint.g, Mint.b, .32f + .2f * pulse));

        for (int worldY = 210; worldY < RouteHeight; worldY += 155)
        {
            float y = worldY - camera;
            if (y < -40 || y > 600)
                continue;

            Color arrow = new Color(Mint.r, Mint.g, Mint.b, .2f + .28f * pulse);
            DrawLine(new Vector2(481, y + 10), new Vector2(500, y - 7), 4, arrow);
            DrawLine(new Vector2(500, y - 7), new Vector2(519, y + 10), 4, arrow);
            DrawBox(Left - 24, y - 15, 12, 30, new Color(Violet.r, Violet.g, Violet.b, .22f + .45f * pulse));
            DrawBox(Right + 12, y - 15, 12, 30, new Color(Violet.r, Violet.g, Violet.b, .22f + .45f * pulse));
            DrawBox(Left - 92, y - 24, 48, 48, new Color(.11f, .08f, .22f));
            DrawBox(Right + 44, y - 24, 48, 48, new Color(.11f, .08f, .22f));
        }

        DrawGate(GateY - camera, GateProgress(player.y), pulse);
        if (!arriving && player.y > RouteHeight - 230)
            DrawHint("W / ↑  TO MOVE UP", 520);
    }

    private void DrawGate(float y, float opening, float pulse)
    {
        if (y < -130 || y > 690)
            return;

        Color crimson = new Color(1, .08f, .12f);
        Color scarlet = new Color(1, .32f, .27f);
        DrawBox(Left - 35, y - 80, Right - Left + 70, 166, new Color(.25f, .035f, .05f));
        DrawBox(Left, y - 58, Right - Left, 118, new Color(.34f, .045f, .065f));
        float light = opening * (.45f + .15f * pulse);
        DrawBox(Left + 12, y - 48, Right - Left - 24, 98, new Color(crimson.r, crimson.g, crimson.b, light));
        for (int i = 0; i < 4; i++)
        {
            float lineY = y - 40 + i * 27;
            DrawBox(Left + 15, lineY, Right - Left - 30, 2,
                new Color(scarlet.r, scarlet.g, scarlet.b, opening * .5f));
        }

        float doorWidth = (Right - Left) * .5f * (1 - opening);
        if (doorWidth > 0)
        {
            DrawBox(Left, y - 58, doorWidth, 118, new Color(.24f, .035f, .05f));
            DrawBox(Right - doorWidth, y - 58, doorWidth, 118, new Color(.24f, .035f, .05f));
            float edge = Mathf.Min(4, doorWidth);
            DrawBox(Left + doorWidth - edge, y - 58, edge, 118, crimson);
            DrawBox(Right - doorWidth, y - 58, edge, 118, crimson);
        }

        DrawBox(Left - 23, y - 70, 25, 144, crimson);
        DrawBox(Right - 2, y - 70, 25, 144, crimson);
        DrawBox(Left - 23, y - 70, Right - Left + 46, 9, scarlet);
        DrawBox(Left - 23, y + 65, Right - Left + 46, 7, scarlet);
        DrawHint("VIOLET WARDEN", y - 92);
    }

    private void DrawHint(string text, float y)
    {
        if (hintStyle == null)
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        GUI.color = new Color(.73f, .81f, .92f);
        GUI.Label(new Rect(0, y, 1000, 34), text, hintStyle);
    }

    public static void DrawTransition(float progress)
    {
        float fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress));
        Color previous = GUI.color;
        DrawBox(0, 0, 1000, 560, new Color(Deep.r, Deep.g, Deep.b, fade));
        GUI.color = previous;
    }

    private static void DrawBox(float x, float y, float width, float height, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
    }

    private static void DrawLine(Vector2 start, Vector2 end, float width, Color color)
    {
        Matrix4x4 previous = GUI.matrix;
        Vector2 delta = end - start;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        GUI.matrix = previous * Matrix4x4.TRS(start, Quaternion.Euler(0, 0, angle), Vector3.one)
            * Matrix4x4.Translate(-start);
        DrawBox(start.x, start.y - width / 2, delta.magnitude, width, color);
        GUI.matrix = previous;
    }
}
