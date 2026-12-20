using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using SaberDeck.Core.Config;

namespace SaberDeck.Platform
{
    /// <summary>Windows DPAPI (CryptProtectData, CurrentUser scope) via crypt32.dll.
    /// Called directly instead of System.Security.Cryptography.ProtectedData so the behaviour does not
    /// depend on how the game's Mono runtime implements that class.</summary>
    internal sealed class DpapiProtector : ISecretProtector
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SaberDeck.v1.obs-password");

        public string Scheme => "dpapi";

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(ref DataBlob pDataIn, string? szDataDescr, ref DataBlob pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DataBlob pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DataBlob pDataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        private const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

        public string Protect(string plaintext)
        {
            var output = Transform(Encoding.UTF8.GetBytes(plaintext), protect: true);
            return Convert.ToBase64String(output);
        }

        public string? Unprotect(string protectedBase64)
        {
            try
            {
                var output = Transform(Convert.FromBase64String(protectedBase64), protect: false);
                return Encoding.UTF8.GetString(output);
            }
            catch (Exception ex) when (ex is FormatException || ex is Win32Exception)
            {
                return null;
            }
        }

        private static byte[] Transform(byte[] input, bool protect)
        {
            var inHandle = GCHandle.Alloc(input, GCHandleType.Pinned);
            var entHandle = GCHandle.Alloc(Entropy, GCHandleType.Pinned);
            var outBlob = new DataBlob();
            try
            {
                var inBlob = new DataBlob { cbData = input.Length, pbData = inHandle.AddrOfPinnedObject() };
                var entBlob = new DataBlob { cbData = Entropy.Length, pbData = entHandle.AddrOfPinnedObject() };
                var ok = protect
                    ? CryptProtectData(ref inBlob, "SaberDeck", ref entBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob);
                if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                return result;
            }
            finally
            {
                if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
                inHandle.Free();
                entHandle.Free();
            }
        }
    }
}
