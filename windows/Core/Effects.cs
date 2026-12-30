namespace EitoRgb.Core;

/// <summary>
/// Efectos que dibuja el propio teclado, con los límites que GearHub declara para el R82 HE. Se guardan con un solo
/// informe y siguen al cerrar la aplicación. Los nombres y la vista previa están en efectos.js.
/// </summary>
/// <param name="Options">Direcciones o variantes que admite.</param>
public sealed record Effect(byte Id, bool HasSpeed = true, bool HasColor = true, int Options = 1)
{
    /// <summary>La velocidad y el brillo van de 0 a 4.</summary>
    public const int MaxLevel = 4;
    const byte Rainbow = 8, SingleColor = 7;

    public static IReadOnlyList<Effect> All { get; } =
    [
        new(1, HasSpeed: false),  // Luz fija
        new(2),                   // Respiración
        new(3, HasColor: false),  // Ciclo de colores
        new(4, Options: 4),       // Onda
        new(5),                   // Ondas al pulsar
        new(6),                   // Estrellas
        new(7, Options: 2),       // Serpiente
        new(8),                   // Rastro al pulsar
        new(9),                   // Convergencia
        new(10),                  // Curva
        new(11, Options: 2),      // Caleidoscopio
        new(12, Options: 2),      // Barrido
        new(14),                  // Rayo al pulsar
        new(15, Options: 2),      // Onda circular
        new(16),                  // Mosaico
        new(17),                  // Nieve
        new(18),                  // Meteoros
        new(19),                  // Apagar al pulsar
    ];

    /// <summary>Los siete bytes del modo, como los envía GearHub.</summary>
    /// <param name="color">Cantidad de luz roja, verde y azul, o null para arcoíris.</param>
    public static byte[] Mode(int id, int speed, int brightness, int option, byte[]? color)
    {
        static void Check(bool ok) { if (!ok) throw new ArgumentException("Efecto o ajuste fuera de la lista."); }
        var effect = All.FirstOrDefault(e => e.Id == id);
        Check(effect is not null && speed is >= 0 and <= MaxLevel && brightness is >= 0 and <= MaxLevel && option >= 0 && option < effect.Options);
        Check(color is null || (effect!.HasColor && color.Length == 3));
        // GearHub nunca envía blanco puro: usa este otro, también con arcoíris.
        if (color is null or [255, 255, 255]) return Bytes(color is null ? Rainbow : SingleColor, [250, 255, 250]);
        return Bytes(SingleColor, color);

        byte[] Bytes(byte kind, byte[] rgb) =>
            [effect!.Id, (byte)(MaxLevel - speed), (byte)brightness, (byte)(option << 4 | kind), .. rgb];
    }
}
