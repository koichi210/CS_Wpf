using System.IO;
using System.Runtime.CompilerServices;

namespace FileEncryption
{
    internal static class StreamUtil
    {
        /// <summary>
        /// count バイト読み切るか終端に達するまで読む。読めたバイト数を返す。
        /// (Stream.Read は要求より少なく返すことがあるため)
        /// </summary>
        public static int ReadFull(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, offset + total, count - total);
                if (read == 0)
                {
                    break;
                }
                total += read;
            }
            return total;
        }

        /// <summary>
        /// 比較にかかる時間が中身に左右されないバイト列比較(MAC の照合用)。
        /// .NET Framework には CryptographicOperations.FixedTimeEquals が無いので自前で用意している。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        public static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }
            return diff == 0;
        }
    }
}
