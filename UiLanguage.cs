global using static NexoClips.UiLanguage;
namespace NexoClips;

internal static class UiLanguage
{
    internal static bool Spanish { get; set; }
    internal static string Local(string es, string en) => Spanish ? es : en;

    // Display localized choices without changing profile data or filter identifiers.
    internal static string DisplayOption(string value) => Spanish ? value : value switch
    {
        "Sí" => "Yes",
        "Grabaciones" => "Recordings",
        "Silencio" => "Mute",
        "Preciso" => "Precise",
        "Corte rápido sin recodificar" => "Fast trim without re-encoding",
        "Todos" => "All",
        "Resolución" => "Resolution",
        "Fluidez" => "Smoothness",
        "Discreto" => "Minimal",
        "Desactivado" => "Off",
        "Completo" => "Full",
        "Fecha" => "Date",
        "Fotos" => "Screenshots",
        "Tamaño" => "Size",
        "Juego" => "Game",
        "Nativa" => "Native",
        "Calidad" => "Quality",
        "Equilibrado" => "Balanced",
        "Rápido" => "Fast",
        "Grande" => "Large",
        "Pequeño" => "Small",
        "Arriba a la izquierda" => "Top left",
        "Arriba a la derecha" => "Top right",
        "Abajo a la izquierda" => "Bottom left",
        "Abajo a la derecha" => "Bottom right",
        _ => value
    };
}
