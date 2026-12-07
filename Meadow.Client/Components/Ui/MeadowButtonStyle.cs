namespace Meadow.Client.Components.Ui;

/// <summary>Die Farbvarianten von .mw-btn (st.primaryBtn / ghostBtn / …).</summary>
public enum MeadowButtonVariant
{
    /// <summary>Nur .mw-btn, ohne Variante.</summary>
    Default,
    Primary,
    Ghost,
    Plain,
    Danger,
    Warning,
    Success
}

/// <summary>Die Groessen von .mw-btn.</summary>
public enum MeadowButtonSize
{
    Normal,
    /// <summary>.mw-btn--wide - die Dialog-Fuesse.</summary>
    Wide,
    /// <summary>.mw-btn--sm - Tabellenzeilen und Mobilkarten.</summary>
    Small,
    /// <summary>.mw-btn--block - volle Breite.</summary>
    Block
}

public static class MeadowButtonClasses
{
    public static string For(MeadowButtonVariant variant, MeadowButtonSize size, string? extra, bool busy)
        => Join(
            "mw-btn",
            variant switch
            {
                MeadowButtonVariant.Primary => "mw-btn--primary",
                MeadowButtonVariant.Ghost => "mw-btn--ghost",
                MeadowButtonVariant.Plain => "mw-btn--plain",
                MeadowButtonVariant.Danger => "mw-btn--danger",
                MeadowButtonVariant.Warning => "mw-btn--warning",
                MeadowButtonVariant.Success => "mw-btn--success",
                _ => null
            },
            size switch
            {
                MeadowButtonSize.Wide => "mw-btn--wide",
                MeadowButtonSize.Small => "mw-btn--sm",
                MeadowButtonSize.Block => "mw-btn--block",
                _ => null
            },
            extra,
            busy ? "is-busy" : null);

    /// <summary>Klassen mit genau einem Leerzeichen dazwischen; leere Teile fallen weg.</summary>
    public static string Join(params string?[] parts)
        => string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}
