using System.Text;

namespace Shrink2Post.Core;

internal static class H264UserData
{
    private const int SeiUnitType = 6;
    private const int UnregisteredUserData = 5;
    private const char TrailingBits = '\u0080';

    // x264 writes only its version and settings.
    private static readonly string X264Uuid = Encoding.Latin1.GetString(
        Convert.FromHexString("dc45e9bde6d948b7962cd820d923eeef"));

    // Takes an Annex B stream as Latin-1 text: one character per byte.
    public static bool IsPresent(string annexB) =>
        annexB
            .Split("\0\0\u0001")
            .Any(unit =>
                unit.Length > 0
                && (unit[0] & 31) == SeiUnitType
                && HoldsUserData(unit));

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

            if (type == UnregisteredUserData
                && !bytes.AsSpan(position, (int)size).StartsWith(
                    X264Uuid,
                    StringComparison.Ordinal))
            {
                return true;
            }

            position += (int)size;
        }

        return false;
    }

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
