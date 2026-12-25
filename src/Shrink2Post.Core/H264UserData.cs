using System.Text;

namespace Shrink2Post.Core;

// Finds what cameras and apps write into a stream. It is no protection against a
// file that was made to hide data, for example behind a broken unit header.
internal static class H264UserData
{
    private const int SeiUnitType = 6;
    private const char TrailingBits = '\u0080';

    // Closed captions (ATSC A/53) are the only registered data that is kept.
    private const string CaptionHeader = "\u00B5\u0000\u0031GA94\u0003";

    // x264 writes only its version and settings.
    private static readonly string X264Uuid = Encoding.Latin1.GetString(
        Convert.FromHexString("dc45e9bde6d948b7962cd820d923eeef"));

    // Takes an Annex B stream as Latin-1 text: one character per byte. It holds
    // only SEI and units with application data, so every other type counts.
    public static bool IsPresent(string annexB) =>
        annexB
            .Split("\0\0\u0001")
            // A 4-byte start code leaves a zero that would read as type 0.
            .Select(unit => unit.TrimEnd('\0'))
            .Any(unit =>
                unit.Length > 0
                && ((unit[0] & 31) != SeiUnitType || HoldsUserData(unit)));

    // A unit that cannot be parsed counts as user data, to be safe.
    private static bool HoldsUserData(string unit)
    {
        // Remove the bytes that keep start codes out of the payload.
        string bytes = unit
            .Replace("\0\0\u0003", "\0\0", StringComparison.Ordinal)
            .TrimEnd('\0');
        int end = bytes.Length - 1;
        if (bytes[end] != TrailingBits)
        {
            return true;
        }

        int position = 1;
        while (position < end)
        {
            long type = ReadNumber(bytes, ref position);
            long size = ReadNumber(bytes, ref position);
            if (size > end - position)
            {
                return true;
            }

            if (!IsHarmless(type, bytes.AsSpan(position, (int)size)))
            {
                return true;
            }

            position += (int)size;
        }

        return false;
    }

    // Lists what is known to be harmless, so an unknown type counts as user data.
    private static bool IsHarmless(long type, ReadOnlySpan<char> payload) =>
        type switch
        {
            // Buffering period, picture timing, pan-scan, recovery point,
            // reference marking
            0 or 1 or 2 or 6 or 7 => true,
            // Frame packing, display orientation, mastering display, content
            // light level, transfer characteristics
            45 or 47 or 137 or 144 or 147 => true,
            // Registered and unregistered user data
            4 => payload.StartsWith(CaptionHeader, StringComparison.Ordinal),
            5 => payload.StartsWith(X264Uuid, StringComparison.Ordinal),
            _ => false,
        };

    // Adds up the FF bytes and the byte after them.
    private static long ReadNumber(string bytes, ref int position)
    {
        long number = 0;
        while (position < bytes.Length)
        {
            char part = bytes[position++];
            number += part;
            if (part != '\u00FF')
            {
                break;
            }
        }

        return number;
    }
}
