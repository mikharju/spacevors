using Raylib_cs;
using Spacevors.Domain;
using Spacevors.Domain.Components;
using Spacevors.Domain.Stats;

namespace Spacevors.Game;

public static class HudRenderer
{
    // Eased display hp: lost segments fade out instead of snapping.
    private static float _displayHp = -1f;
    private static EntityManager? _displayWorld;
    private static float _gameOverStartedAt = -1f;

    // Proportional hp bar: a fixed-length track, a colored fill gliding to the current ratio
    // (eased on loss), green→amber→red, and the exact numbers beside it. One constant-cost bar
    // for any max hp — the old pip-per-hp loop drew 40,000 pips in the missile test worlds and
    // put 180ms into the hud.health render pass.
    public static void DrawHealthBar(EntityManager em, Entity playerEntity, int windowWidth, int windowHeight)
    {
        var playerHealth = em.GetComponent<Health>(playerEntity);
        int barWidth = (int)(windowWidth * 0.12f);
        int barHeight = 14;
        int paddingX = (int)(windowWidth * 0.015f);
        int paddingY = (int)(windowHeight * 0.02f);
        int max = Math.Max(1, playerHealth.Max);

        // A new world or gained hp snaps to the truth; only lost hp eases down.
        bool newWorld = !ReferenceEquals(_displayWorld, em);
        _displayWorld = em;
        if (newWorld || _displayHp < 0f || playerHealth.Current > _displayHp)
        {
            _displayHp = playerHealth.Current;
        }
        else if (playerHealth.Current < _displayHp)
        {
            _displayHp = Ui.EaseToward(_displayHp, playerHealth.Current, 8f, (float)Raylib.GetFrameTime());
        }

        float displayRatio = Math.Clamp(_displayHp / max, 0f, 1f);
        Color healthColor = Palette.HealthColor(Math.Clamp((float)playerHealth.Current / max, 0f, 1f));

        Ui.DrawRoundedRect(paddingX, paddingY, barWidth, barHeight, 3, Palette.TrackDark);
        int fillWidth = (int)(barWidth * displayRatio);
        if (fillWidth > 0)
            Ui.DrawRoundedRect(paddingX, paddingY, fillWidth, barHeight, 3, healthColor);

        string text = $"{playerHealth.Current}/{playerHealth.Max}";
        Raylib.DrawText(text, paddingX + barWidth + 10, paddingY, 14, Palette.TextMuted);

        DrawShieldBar(em, playerEntity, paddingX, paddingY, barWidth, max);
    }

    // The shield pool riding above the health bar, on that bar's own scale: the track runs as far as the
    // pool can hold — a 16-point pool on a 40 hp hull covers 40% of the bar's width — and the fill is
    // what is banked right now. While the shock is up the fill goes dim: spent, not refilling yet.
    // Nothing at all is drawn for a hull that has no shield, so a run that never bought the card gets no
    // unexplained widget (the same rule the salvage icon follows), and the cost is two rects whatever the
    // pool (TROUBLE_SHOOTING #61).
    private static void DrawShieldBar(EntityManager em, Entity playerEntity, int paddingX, int paddingY, int barWidth, int maxHealth)
    {
        if (!em.TryGetComponent<Shield>(playerEntity, out var shield)) return;

        const int BarHeight = 5;
        int top = paddingY - BarHeight - 3;
        int trackWidth = (int)(barWidth * Math.Clamp(shield.Max / (float)maxHealth, 0f, 1f));
        int fillWidth = (int)(barWidth * Math.Clamp(shield.Points / maxHealth, 0f, 1f));

        Ui.DrawRoundedRect(paddingX, top, trackWidth, BarHeight, 2, Palette.TrackDark);
        if (fillWidth <= 0) return;

        var fillColor = shield.Offline > 0f ? Ui.WithAlpha(Palette.ShieldLit, 0.4f) : Palette.ShieldLit;
        Ui.DrawRoundedRect(paddingX, top, fillWidth, BarHeight, 2, fillColor);
    }

    // Thin top-edge xp bar: full-width track, accent fill for how far this level still has to go, and the
    // level plus the run's total XP at the right end. The bar shows one level's slice, so the total is what
    // tells a long run from a short one.
    public static void DrawXpBar(EntityManager em, Entity playerEntity, int windowWidth, int windowHeight)
    {
        var player = em.GetComponent<Player>(playerEntity);
        float progress = UpgradeStats.LevelProgress(player.Level, player.Xp);

        const int BarHeight = 3;
        Raylib.DrawRectangle(0, 0, windowWidth, BarHeight, Palette.TrackDark);
        if (progress > 0f)
            Raylib.DrawRectangle(0, 0, (int)(windowWidth * progress), BarHeight, Palette.Accent);

        string level = $"LV {player.Level}  {player.Xp} XP";
        const int Font = 12;
        Raylib.DrawText(level, windowWidth - Raylib.MeasureText(level, Font) - 10, 6, Font, Palette.TextMuted);
    }

    // Salvage charges, drawn under the level readout as the same capsule that lies in the field — the
    // icon is held still so the count stays legible, and nothing is drawn until the player has one, so a
    // run that has never seen salvage has no unexplained widget on screen. Fixed draw count: one icon and
    // one number whatever the count (TROUBLE_SHOOTING #61 — a per-unit HUD loop is a landmine).
    public static void DrawRerollStock(EntityManager em, Entity playerEntity, int windowWidth, int windowHeight)
    {
        if (!em.TryGetComponent<RerollStock>(playerEntity, out var stock) || stock.Count <= 0) return;

        const int Font = 12;
        const int RightMargin = 10;
        const int RowY = 24;
        const int IconGap = 6;

        string text = $"x{stock.Count}";
        int textWidth = Raylib.MeasureText(text, Font);
        float iconRadius = RenderHelpers.SalvageIconRadius(1f);
        float iconCx = windowWidth - RightMargin - textWidth - IconGap - iconRadius;
        float iconCy = RowY + Font / 2f;

        RenderHelpers.DrawSalvageCapsule(iconCx, iconCy, iconRadius, spin: 0f);
        Raylib.DrawText(text, windowWidth - RightMargin - textWidth, RowY, Font, Palette.TextMuted);
    }

    // The threat readout along the bottom edge: the same row the game logs once a second (ThreatMeter),
    // drawn only when diagnostics mode is on.
    public static void DrawThreatReadout(string line, int windowWidth, int windowHeight)
    {
        const int Font = 14;
        int paddingX = (int)(windowWidth * 0.015f);
        int paddingY = (int)(windowHeight * 0.02f);
        Raylib.DrawText(line, paddingX, windowHeight - paddingY - Font, Font, Palette.TextMuted);
    }

    // Fades a dark overlay in over the scene, then the title, accent rule and restart hint.
    public static void DrawGameOverText(int windowWidth, int windowHeight)
    {
        if (_gameOverStartedAt < 0f) _gameOverStartedAt = (float)Raylib.GetTime();
        float fade = Ui.FadeAlpha(_gameOverStartedAt, 0.5f);

        Raylib.DrawRectangle(0, 0, windowWidth, windowHeight, new Color((byte)0, (byte)0, (byte)0, (byte)(140 * fade)));

        const string Text = "GAME OVER";
        const int FontSize = 40;
        int textWidth = Raylib.MeasureText(Text, FontSize);
        int x = windowWidth / 2 - textWidth / 2;
        int y = windowHeight / 2 - 40;
        Raylib.DrawText(Text, x, y, FontSize, Ui.WithAlpha(Palette.TextBright, fade));
        Raylib.DrawRectangle(x, y + FontSize + 6, textWidth, 2, Ui.WithAlpha(Palette.Accent, 0.8f * fade));

        const string Hint = "Press R to restart";
        const int HintSize = 18;
        Raylib.DrawText(Hint, windowWidth / 2 - Raylib.MeasureText(Hint, HintSize) / 2, y + FontSize + 24,
            HintSize, Ui.WithAlpha(Palette.TextMuted, fade));
    }

    public static void ResetGameOverFade() => _gameOverStartedAt = -1f;
}
