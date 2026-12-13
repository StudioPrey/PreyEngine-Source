using System.Runtime.InteropServices;
using System.Text;

namespace MyEngine.Launcher.Services;

internal static class AccountVault
{
    private static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PreyEngine", "launcher.session");

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Length; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static byte[] Transform(byte[] bytes, bool protect)
    {
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        Blob output = default;
        try
        {
            var input = new Blob { Length = bytes.Length, Data = pinned.AddrOfPinnedObject() };
            var success = protect
                ? CryptProtectData(ref input, 0, 0, 0, 0, 1, out output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, 1, out output);
            if (!success) throw new IOException("Windows could not access the account vault.");
            var result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, result.Length);
            return result;
        }
        finally
        {
            pinned.Free();
            if (output.Data != 0) LocalFree(output.Data);
        }
    }

    public static string? Load() => OperatingSystem.IsWindows() && File.Exists(FileName)
        ? Encoding.ASCII.GetString(Transform(File.ReadAllBytes(FileName), false)) : null;

    public static void Save(string token)
    {
        if (!OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        var temp = FileName + "." + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temp, Transform(Encoding.ASCII.GetBytes(token), true));
        File.Move(temp, FileName, true);
    }

    public static void Clear()
    {
        if (OperatingSystem.IsWindows()) File.Delete(FileName);
    }
}
