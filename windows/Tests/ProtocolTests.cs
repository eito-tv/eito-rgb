using System.Text.RegularExpressions;
using EitoRgb.Core;
using Xunit;

namespace EitoRgb.Tests;

public class ProtocolTests
{
    static readonly byte[] EitoMode = Protocol.PictureMode(Protocol.EitoSlot);

    /// <summary>La posición, el ancho y la fila de cada tecla salen de mapa.js, que también usa el editor web.</summary>
    [Fact]
    public void Key_map_matches_the_shared_one()
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "js", "mapa.js")).ReplaceLineEndings("\n");
        var slotRows = Regex.Match(source, @"const slots=\[(.*?)\];", RegexOptions.Singleline).Groups[1].Value
            .Split("],").Select(line => Regex.Matches(line, @"\d+").Select(m => int.Parse(m.Value)).ToArray()).ToArray();
        var rows = Regex.Match(source, @"const rows=\[(.*?)\];", RegexOptions.Singleline).Groups[1].Value
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim().TrimEnd(',')[1..^1].Replace(@"\\", @"\").Replace(@"\'", "'")).ToArray();
        var expected = new List<Key>();
        for (var row = 0; row < rows.Length; row++)
        {
            int x = 0, index = 0;
            foreach (var part in rows[row].Split(' '))
            {
                var colon = part.LastIndexOf(':');
                var (label, width) = colon > 0 ? (part[..colon], int.Parse(part[(colon + 1)..])) : (part, 4);
                if (label != "_" && !(row == 0 && label == ".")) expected.Add(new(slotRows[row][index++], row, x, width));
                x += width;
            }
        }
        Assert.Equal(80, expected.Count);
        Assert.Equal(expected, KeyMap.Keys);
        Assert.Equal(80, Protocol.KeySlots.Count);
    }

    [Fact]
    public void Reports_match_the_documented_bytes()
    {
        Assert.Equal([0x8F, 0, 0, 0, 0, 0, 0, 0x70], Protocol.Query(Protocol.GetInfo)[..8]);
        Assert.Equal([0x8C, 4, 255, 5, 0, 0, 0, 0x6B], Protocol.PictureQuery(4, 5)[..8]);
        Assert.Equal([7, 13, 4, 4, 64, 0, 200, 200, 19], Protocol.ModeReport(EitoMode)[..9]);
        var picture = Enumerable.Range(0, 378).Select(n => (byte)n).ToArray();
        Assert.Equal([12, 4, 255, 0, 56, 0, 0, 184, 0, 1], Protocol.PictureBlock(4, picture, 0)[..10]);
        Assert.Equal([12, 4, 255, 6, 42, 1, 0, 191, 80, 81], Protocol.PictureBlock(4, picture, 6)[..10]);
        Assert.Equal([12, 1, 255, 0, 56, 0, 0, 187], Protocol.PictureBlock(1, picture, 0)[..8]);
        Assert.All(Protocol.PictureBlock(4, picture, 6)[50..], b => Assert.Equal(0, b));
        // Lo que envía el programa oficial al elegir color de pantalla y música.
        Assert.Equal([0x07, 0x15, 4, 4, 0, 0xFA, 0xFF, 0xFA, 0xE8], Protocol.ModeReport(Protocol.ScreenMode)[..9]);
        Assert.Equal([0x07, 0x16, 4, 4, 0, 0xFA, 0xFF, 0xFA, 0xE7], Protocol.ModeReport(Protocol.MusicMode(0, 4, null))[..9]);
        Assert.Equal([22, 4, 2, 0x24, 255, 0, 9], Protocol.MusicMode(2, 2, [255, 0, 9]));
        Assert.Equal([22, 4, 4, 0x14, 250, 255, 250], Protocol.MusicMode(1, 4, [255, 255, 255]));
        Assert.Equal([0x0D, 0, 0, 0, 0, 0, 0, 0xF2, 0, 1, 2, 3, 4, 5, 6, 0], Protocol.Bands([0, 1, 2, 3, 4, 5, 6, 0, 1, 2, 3, 4, 5, 6, 0, 1])[..16]);
        Assert.Equal([0x0E, 0xFF, 0, 0, 0, 0, 0, 0xF2], Protocol.ScreenColor(255, 0, 0)[..8]);
        Assert.Equal([0x0E, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0xF4], Protocol.ScreenColor(255, 255, 255)[..8]);
    }

    [Fact]
    public void Key_settings_use_the_pages_GearHub_sends()
    {
        Assert.Equal([0xE5, 0, 1, 3, 0, 0, 0, 0x16], Protocol.KeysQuery(KeyColumn.Press, 3)[..8]);
        Assert.Equal((4, 2), (Protocol.KeyReadPages(KeyColumn.Press), Protocol.KeyReadPages(KeyColumn.Mode)));
        Assert.Equal((5, 3), (Protocol.KeyWritePages(KeyColumn.Press), Protocol.KeyWritePages(KeyColumn.Mode)));
        var distances = Enumerable.Range(0, 256).Select(n => (byte)(n % 2 == 0 ? n : 0)).ToArray();
        Assert.Equal([0x65, 1, 1, 0, 0, 0, 0, 0x98, 0, 0, 2, 0], Protocol.KeysPage(KeyColumn.Release, distances, 0, last: false)[..12]);
        var end = Protocol.KeysPage(KeyColumn.Release, distances, 4, last: true);
        Assert.Equal([0x65, 1, 1, 4, 1, 0, 0, 0x93, 224, 0, 226, 0], end[..12]);
        Assert.All(end[40..], b => Assert.Equal(0, b)); // La última lleva 32 bytes.
        Assert.All(Protocol.KeysPage(KeyColumn.Mode, [.. Enumerable.Repeat((byte)128, 128)], 2, last: false)[24..], b => Assert.Equal(0, b)); // Y aquí, 16.
        Assert.Throws<ArgumentException>(() => Protocol.KeysPage(KeyColumn.SnapPartner, new byte[128], 0, false));
        Assert.Throws<ArgumentException>(() => Protocol.KeysPage(KeyColumn.Press, new byte[128], 0, false));
        Assert.Throws<ArgumentException>(() => Protocol.KeysPage(KeyColumn.Press, new byte[256], 5, false));
    }

    [Fact]
    public void Only_known_reports_pass_the_gate()
    {
        var picture = new byte[378];
        picture[42] = 255;
        foreach (var command in new[] { Protocol.GetInfo, Protocol.GetProfile, Protocol.GetMode, Protocol.GetFeatures })
            Assert.Equal(ReportKind.Read, Protocol.Classify(Protocol.Query(command)));
        for (var n = 0; n < 7; n++)
            for (var slot = 1; slot < 5; slot++) Assert.Equal(ReportKind.Write, Protocol.Classify(Protocol.PictureBlock(slot, picture, n)));
        Assert.Equal(ReportKind.Write, Protocol.Classify(Protocol.ModeReport(EitoMode)));
        for (byte slot = 0; slot < 5; slot++) Assert.Equal(ReportKind.Read, Protocol.Classify(Protocol.PictureQuery(slot, 0)));

        // Los demás comandos no pasan: restablecer, reiniciar, opciones, calibración y firmware.
        for (var command = 0; command < 256; command++)
        {
            if (command is 0x8F or 0x84 or 0x87 or 0x8C or 0x0C or 0x07 or 0xE6 or 0xE5 or 0x65 or 0x0A or 0x8A or 0x83 or 0x89 or 0x8B or 0x03 or 0x04 or 0x0B or 0x10) continue;
            // Sin datos, el color de pantalla y la música solo se apagan.
            Assert.Equal(command is 0x0E or 0x0D ? ReportKind.Live : ReportKind.Forbidden, Protocol.Classify(Protocol.Query((byte)command)));
        }

        // El patrón 1 no se puede escribir de ninguna forma.
        Assert.Throws<ArgumentOutOfRangeException>(() => Protocol.PictureBlock(0, picture, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Protocol.PictureBlock(5, picture, 0));
        for (var n = 0; n < 7; n++) Rejected(Protocol.PictureBlock(4, picture, n), r => r[1] = 0);
        Rejected(Protocol.PictureBlock(4, picture, 0), r => r[1] = 5);        // patrón que no existe
        Rejected(Protocol.PictureBlock(4, picture, 0), r => r[3] = 7);        // bloque fuera de rango
        Rejected(Protocol.PictureBlock(4, picture, 0), r => r[4] = 63);       // tamaño distinto
        Rejected(Protocol.PictureBlock(4, picture, 6), r => r[60] = 1);       // relleno con datos
        Rejected(Protocol.PictureBlock(4, picture, 0), r => r[7]++, fix: false);
        Rejected(Protocol.PictureQuery(4, 0), r => r[1] = 5);
        Rejected(Protocol.PictureQuery(4, 0), r => r[3] = 6);
        Rejected(Protocol.Query(Protocol.GetInfo), r => r[20] = 1, fix: false);
        Rejected(Protocol.ModeReport(EitoMode), r => { r[1] = 20; r[8] = (byte)(255 - Protocol.Sum(r.AsSpan(0, 8))); }, fix: false);
        Assert.Equal(ReportKind.Live, Protocol.Classify(Protocol.ScreenColor(1, 2, 3)));
        for (var position = 4; position < 64; position++)
            if (position != 7) Rejected(Protocol.ScreenColor(1, 2, 3), r => r[position] = 1);
        var bands = Enumerable.Repeat((byte)6, 16).ToArray();
        Assert.Equal(ReportKind.Live, Protocol.Classify(Protocol.Bands(bands)));
        for (var position = 1; position < 64; position++)                     // ni alturas de más de 6 ni datos fuera de su sitio
            if (position != 7) Rejected(Protocol.Bands(bands), r => r[position] = 7);
        Assert.Throws<ArgumentException>(() => Protocol.Bands([7, .. bands[1..]]));
        Assert.Equal(ReportKind.Forbidden, Protocol.Classify(Protocol.Bands(bands).AsSpan(0, 63)));

        // Qué hace cada tecla: solo las 80 teclas, sueltas, en una de las dos capas y con acciones conocidas.
        byte[] escape = [0, 0, 0x29, 0];
        for (var slot = 0; slot < 256; slot++)
        {
            var write = Protocol.ActionReport(0, 14, escape, last: false);
            write[2] = (byte)slot;
            write[7] = 0;
            write[7] = (byte)(255 - Protocol.Sum(write.AsSpan(0, 7)));
            Assert.Equal(Protocol.KeySlots.Contains(slot) ? ReportKind.Actions : ReportKind.Forbidden, Protocol.Classify(write));
        }
        Rejected(Protocol.ActionReport(0, 14, escape, true), r => r[1] = 4);  // perfil que no existe
        Rejected(Protocol.ActionReport(0, 14, escape, true), r => r[6] = 2);  // una capa que no se usa
        Assert.Equal(ReportKind.Actions, Protocol.Classify(Protocol.ActionReport(3, 14, escape, true, layer: 1)));
        Assert.Equal([0x0A, 3, 14, 0, 0, 1, 1, 0xE2], Protocol.ActionReport(3, 14, escape, true, layer: 1)[..8]);
        Assert.Equal(ReportKind.Read, Protocol.Classify(Protocol.ActionsQuery(3, 7, layer: 1)));
        Rejected(Protocol.ActionReport(0, 14, escape, true), r => r[8] = 2);  // clase de acción desconocida
        Rejected(Protocol.ActionReport(0, 14, escape, true), r => r[12] = 1);
        Assert.Equal(ReportKind.Read, Protocol.Classify(Protocol.ActionsQuery(3, 7)));
        Rejected(Protocol.ActionsQuery(0, 0), r => r[3] = 8);
        Rejected(Protocol.ActionsQuery(0, 0), r => r[4] = 2);

        // De los ajustes por tecla se leen las columnas conocidas y se escriben siete, con valores posibles.
        for (var column = 0; column < 256; column++)
        {
            var known = Enum.IsDefined((KeyColumn)column);
            Assert.Equal(known ? ReportKind.Read : ReportKind.Forbidden, Protocol.Classify(Protocol.KeysQuery((KeyColumn)column, 0)));
            var write = Protocol.KeysPage(KeyColumn.Press, new byte[256], 0, last: true);
            (write[1], write[7]) = ((byte)column, 0);
            write[7] = (byte)(255 - Protocol.Sum(write.AsSpan(0, 7)));
            Assert.Equal(column is 0 or 1 or 2 or 3 or 5 or 6 or 7 or 251 ? ReportKind.Keys : ReportKind.Forbidden, Protocol.Classify(write));
        }
        Rejected(Protocol.KeysQuery(KeyColumn.Mode, 0), r => r[3] = 2);
        Rejected(Protocol.KeysQuery(KeyColumn.Press, 0), r => r[2] = 0);       // por tecla suelta
        Rejected(Protocol.KeysPage(KeyColumn.Press, new byte[256], 0, false), r => r[2] = 0);
        Rejected(Protocol.KeysPage(KeyColumn.Press, new byte[256], 0, false), r => r[3] = 5);
        Rejected(Protocol.KeysPage(KeyColumn.Press, new byte[256], 0, false), r => r[4] = 2);
        Rejected(Protocol.KeysPage(KeyColumn.Press, new byte[256], 4, false), r => r[40] = 1); // fuera de la columna
        Rejected(Protocol.KeysPage(KeyColumn.Press, new byte[256], 0, false), r => (r[8], r[9]) = (0x21, 3)); // más de 4 mm
        Rejected(Protocol.KeysPage(KeyColumn.Mode, new byte[128], 0, false), r => r[8] = 8);   // función desconocida
        // La pareja de SnapKey va tecla por tecla.
        Assert.Equal([0x65, 9, 0, 21, 1, 0, 0, 0x7B, 9, 0], Protocol.PartnerReport(21, 9, last: true)[..10]);
        Assert.Equal(ReportKind.Keys, Protocol.Classify(Protocol.PartnerReport(21, 255, last: false)));
        Rejected(Protocol.PartnerReport(21, 9, true), r => r[8] = 128);
        Rejected(Protocol.PartnerReport(21, 9, true), r => r[9] = 1);
        Rejected(Protocol.PartnerReport(21, 9, true), r => r[3] = 10);  // no es una tecla
        Rejected(Protocol.PartnerReport(21, 9, true), r => r[2] = 1);   // en página
        Rejected(Protocol.PartnerReport(21, 9, true), r => r[1] = 7);

        static void Rejected(byte[] report, Action<byte[]> change, bool fix = true)
        {
            change(report);
            if (fix) report[7] = (byte)(255 - Protocol.Sum(report.AsSpan(0, 7)));
            Assert.Equal(ReportKind.Forbidden, Protocol.Classify(report));
        }
    }

    [Fact]
    public void Restorable_modes()
    {
        Assert.True(Protocol.IsRestorable([15, 2, 4, 8, 250, 255, 250]));
        Assert.True(Protocol.IsRestorable([13, 4, 4, 0, 0, 200, 200]));
        Assert.True(Protocol.IsRestorable(EitoMode));
        Assert.True(Protocol.IsRestorable([21, 4, 4, 0, 0, 0, 0]));
        Assert.All([Protocol.ScreenMode, Protocol.MusicMode(2, 0, null)], mode => Assert.True(Protocol.IsRestorable(mode) && Protocol.ExpectsLive(mode)));
        Assert.False(Protocol.ExpectsLive(Effect.Mode(1, 0, 4, 0, [255, 255, 255]))); // Una luz fija de la persona no es la luz en vivo.
        Assert.False(Protocol.IsRestorable([13, 4, 4, 0x50, 0, 200, 200]));
        Assert.False(Protocol.IsRestorable([20, 4, 4, 0, 0, 0, 0]));
        Assert.False(Protocol.IsRestorable([25, 4, 4, 0, 0, 0, 0]));
        Assert.False(Protocol.IsRestorable([1, 9, 4, 0, 0, 0, 0]));
        Assert.False(Protocol.IsRestorable([1, 4, 5, 0, 0, 0, 0]));
    }

    [Fact]
    public void Effects_are_the_ones_GearHub_declares()
    {
        // Lo que envía GearHub para la onda circular arcoíris de Eito: velocidad 2 de 4 y brillo máximo.
        Assert.Equal([15, 2, 4, 8, 250, 255, 250], Effect.Mode(15, 2, 4, 0, null));
        Assert.Equal([4, 0, 3, 0x37, 255, 20, 0], Effect.Mode(4, 4, 3, 3, [255, 20, 0]));
        Assert.Equal([1, 4, 4, 7, 250, 255, 250], Effect.Mode(1, 0, 4, 0, [255, 255, 255]));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 14, 15, 16, 17, 18, 19], Effect.All.Select(e => (int)e.Id));
        foreach (var effect in Effect.All)
            for (var option = 0; option < effect.Options; option++)
                Assert.True(Protocol.IsRestorable(Effect.Mode(effect.Id, 4, 4, option, null)));

        Assert.Throws<ArgumentException>(() => Effect.Mode(13, 0, 4, 0, null)); // Las imágenes van por otro camino.
        Assert.Throws<ArgumentException>(() => Effect.Mode(22, 0, 4, 0, null));
        Assert.Throws<ArgumentException>(() => Effect.Mode(15, 5, 4, 0, null));
        Assert.Throws<ArgumentException>(() => Effect.Mode(15, -1, 4, 0, null));
        Assert.Throws<ArgumentException>(() => Effect.Mode(15, 4, 5, 0, null));
        Assert.Throws<ArgumentException>(() => Effect.Mode(15, 4, 4, 2, null));
        Assert.Throws<ArgumentException>(() => Effect.Mode(3, 4, 4, 0, [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => Effect.Mode(4, 4, 4, 0, [1, 2]));
    }

    [Fact]
    public void Colors_follow_the_curve_of_the_screen()
    {
        Assert.Equal([255, 56, 0], KeyColors.ToLight(new(1, 128 / 255f, 1 / 255f)));
        Assert.Equal([255, 128, 0], KeyColors.ToSeen(new(1, 56 / 255f, 0)));
    }
}
