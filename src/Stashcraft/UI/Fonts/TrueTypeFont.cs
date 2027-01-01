using System.Buffers.Binary;

namespace Stashcraft.UI.Fonts;

/// <summary>The two facts ImGui needs from a font file but doesn't read itself.</summary>
internal sealed class TrueTypeFont
{
    // Dalamud and the game put their own icons from here on, so a text font never claims them.
    private const int PrivateUseStart = 0xE000;
    private const int FirstPrintable = 0x20;

    private TrueTypeFont(float lineHeightPerEm, ushort[] ownRanges, ushort[] fallbackRanges)
    {
        LineHeightPerEm = lineHeightPerEm;
        OwnRanges = ownRanges;
        FallbackRanges = fallbackRanges;
    }

    /// <summary>
    /// The design's sizes follow CSS, which measures the em. ImGui measures ascent plus descent.
    /// Multiplying a CSS size by this gives the ImGui size that looks the same.
    /// </summary>
    public float LineHeightPerEm { get; }

    /// <summary>The characters the font has, as zero-terminated pairs for ImGui.</summary>
    public ushort[] OwnRanges { get; }

    /// <summary>Every other character. Dalamud replaces any character a fallback font is asked for, so the two can't overlap.</summary>
    public ushort[] FallbackRanges { get; }

    public static TrueTypeFont Read(string path) => Parse(File.ReadAllBytes(path));

    private static TrueTypeFont Parse(byte[] file)
    {
        var unitsPerEm = U16(file, Table(file, "head") + 18);
        var hhea = Table(file, "hhea");
        var ascent = (short)U16(file, hhea + 4);
        var descent = (short)U16(file, hhea + 6);

        var covered = ReadCharacters(file, Table(file, "cmap"));
        return new TrueTypeFont(
            (ascent - descent) / (float)unitsPerEm,
            ToRanges(character => covered[character]),
            ToRanges(character => !covered[character]));
    }

    private static int Table(byte[] file, string tag)
    {
        var count = U16(file, 4);
        for (var i = 0; i < count; i++)
        {
            var record = 12 + (i * 16);
            if (tag.Select((letter, offset) => file[record + offset] == letter).All(same => same))
                return (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(record + 8));
        }

        throw new InvalidDataException($"The font has no '{tag}' table.");
    }

    private static bool[] ReadCharacters(byte[] file, int cmap)
    {
        var count = U16(file, cmap + 2);
        for (var i = 0; i < count; i++)
        {
            var subtable = cmap + (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(cmap + 4 + (i * 8) + 4));
            if (U16(file, subtable) == 4)
                return ReadFormat4(file, subtable);
        }

        throw new InvalidDataException("The font has no format 4 character map.");
    }

    private static bool[] ReadFormat4(byte[] file, int subtable)
    {
        var covered = new bool[0x10000];
        var doubledSegments = U16(file, subtable + 6);
        var ends = subtable + 14;
        var starts = ends + doubledSegments + 2;
        var deltas = starts + doubledSegments;
        var offsets = deltas + doubledSegments;
        for (var segment = 0; segment < doubledSegments; segment += 2)
        {
            var start = U16(file, starts + segment);
            var end = U16(file, ends + segment);
            var delta = U16(file, deltas + segment);
            var offset = U16(file, offsets + segment);
            for (int character = start; character <= end && character < PrivateUseStart; character++)
            {
                var glyph = offset == 0
                    ? character
                    : U16(file, offsets + segment + offset + ((character - start) * 2));
                covered[character] = (offset != 0 && glyph == 0) ? false : ((glyph + delta) & 0xFFFF) != 0;
            }
        }

        return covered;
    }

    private static ushort[] ToRanges(Func<int, bool> include)
    {
        var ranges = new List<ushort>();
        for (var character = FirstPrintable; character < 0xFFFF; character++)
        {
            if (!include(character))
                continue;

            var start = character;
            while (character + 1 < 0xFFFF && include(character + 1))
                character++;
            ranges.Add((ushort)start);
            ranges.Add((ushort)character);
        }

        ranges.Add(0);
        return [.. ranges];
    }

    private static ushort U16(byte[] file, int offset) => BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(offset));
}
