using System.Collections.Generic;
using System.IO;

namespace FrontierTaleJapanese
{
    /// <summary>
    /// フォントの cmap 表から、収録している文字の一覧を読む（形式 4 と 12）。
    /// </summary>
    internal static class FontCoverage
    {
        public static HashSet<uint> Read(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            var result = new HashSet<uint>();
            int numTables = U16(data, 4);
            int cmap = -1;
            for (int i = 0; i < numTables; i++)
            {
                int record = 12 + i * 16;
                if (data[record] == 'c' && data[record + 1] == 'm' && data[record + 2] == 'a' && data[record + 3] == 'p')
                {
                    cmap = (int)U32(data, record + 8);
                }
            }
            if (cmap < 0)
            {
                throw new InvalidDataException("cmap が見つかりません");
            }
            int subtables = U16(data, cmap + 2);
            int format4 = -1;
            int format12 = -1;
            for (int i = 0; i < subtables; i++)
            {
                int record = cmap + 4 + i * 8;
                int offset = cmap + (int)U32(data, record + 4);
                int format = U16(data, offset);
                if (format == 12)
                {
                    format12 = offset;
                }
                else if (format == 4)
                {
                    format4 = offset;
                }
            }
            if (format12 >= 0)
            {
                uint groups = U32(data, format12 + 12);
                for (uint g = 0; g < groups; g++)
                {
                    int group = format12 + 16 + (int)g * 12;
                    uint start = U32(data, group);
                    uint end = U32(data, group + 4);
                    for (uint c = start; c <= end; c++)
                    {
                        result.Add(c);
                    }
                }
            }
            else if (format4 >= 0)
            {
                int segments = U16(data, format4 + 6) / 2;
                int ends = format4 + 14;
                int starts = ends + segments * 2 + 2;
                for (int s = 0; s < segments; s++)
                {
                    int end = U16(data, ends + s * 2);
                    int start = U16(data, starts + s * 2);
                    for (int c = start; c <= end && c != 0xFFFF; c++)
                    {
                        result.Add((uint)c);
                    }
                }
            }
            else
            {
                throw new InvalidDataException("対応する cmap の形式がありません");
            }
            return result;
        }

        private static int U16(byte[] d, int o) => (d[o] << 8) | d[o + 1];

        private static uint U32(byte[] d, int o) => ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3];
    }
}
