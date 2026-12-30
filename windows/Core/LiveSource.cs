namespace EitoRgb.Core;

/// <summary>Lo que sigue el teclado en vivo: la música, la pantalla o un movimiento. Se usa desde un solo hilo, que también lo cierra.</summary>
public interface ILiveSource : IDisposable
{
    /// <summary>Lo que no va bien, en palabras para la persona, o null.</summary>
    string? Problem { get; }
    /// <summary>El modo del teclado que hace falta. Solo cambia si la persona elige otra cosa.</summary>
    byte[] Mode { get; }
    /// <summary>El informe de este momento.</summary>
    /// <param name="seconds">Tiempo desde que empezó.</param>
    byte[] Next(double seconds);
}
