// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Runtime.InteropServices;

namespace Rashtreeya.Infrastructure.Storage;

/// <summary>
/// Process-wide owned SQLCipher 4.19.0 native initializer consuming Framework's admitted
/// e_sqlcipher dynamic library and SQLitePCLRaw.core 3.0.6-innvt.owned2 frozen provider API.
/// </summary>
public static class RashtreeyaSqlCipherRuntime
{
    private const string LibraryName = "e_sqlcipher";
    private const int MinimumSqliteVersion = 3_046_001;

    private static readonly object Gate = new();
    private static bool _initialized;
    private static IntPtr _handle;
    private static string _loadedVersion = string.Empty;

    public static bool IsInitialized => _initialized;
    public static string LoadedSqliteVersion => _loadedVersion;

    public static void EnsureInitialized()
    {
        if (_initialized)
            return;

        lock (Gate)
        {
            if (_initialized)
                return;

            var handle = LoadOwnedSqlCipherLibrary();
            var resolver = new OwnedFunctionResolver(handle);

            if (resolver.GetFunctionPointer("sqlite3_key") == IntPtr.Zero ||
                resolver.GetFunctionPointer("sqlite3_rekey") == IntPtr.Zero)
            {
                throw new EntryPointNotFoundException(
                    "Owned SQLCipher native library must export sqlite3_key and sqlite3_rekey.");
            }

            SQLitePCL.SQLite3Provider_dynamic_cdecl.Setup(LibraryName, resolver);
            var provider = new SQLitePCL.SQLite3Provider_dynamic_cdecl();
            SQLitePCL.raw.InstallAndFreezeProvider(provider);

            if (!string.Equals(SQLitePCL.raw.GetNativeLibraryName(), LibraryName, StringComparison.Ordinal))
                throw new InvalidOperationException("Another SQLite provider already owns this process.");

            var versionNumber = SQLitePCL.raw.sqlite3_libversion_number();
            if (versionNumber < MinimumSqliteVersion)
                throw new InvalidOperationException($"SQLCipher requires SQLite >= 3.46.1 (found {versionNumber}).");

            _handle = handle;
            _loadedVersion = SQLitePCL.raw.sqlite3_libversion().utf8_to_string();
            _initialized = true;
        }
    }

    private static IntPtr LoadOwnedSqlCipherLibrary()
    {
        if (NativeLibrary.TryLoad(LibraryName, typeof(SQLitePCL.SQLite3Provider_dynamic_cdecl).Assembly, searchPath: null, out var handle))
            return handle;

        var fileName = OperatingSystem.IsMacOS() ? "libe_sqlcipher.dylib"
            : (OperatingSystem.IsLinux() || OperatingSystem.IsAndroid()) ? "libe_sqlcipher.so"
            : OperatingSystem.IsWindows() ? "e_sqlcipher.dll"
            : throw new PlatformNotSupportedException("Unsupported platform for dynamic SQLCipher runtime.");

        var localPath = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(localPath))
            return NativeLibrary.Load(localPath);

        throw new DllNotFoundException($"Owned SQLCipher native library '{fileName}' was not staged in '{AppContext.BaseDirectory}'.");
    }

    private sealed class OwnedFunctionResolver(IntPtr handle) : SQLitePCL.IGetFunctionPointer
    {
        public IntPtr GetFunctionPointer(string name) =>
            NativeLibrary.TryGetExport(handle, name, out var address) ? address : IntPtr.Zero;
    }
}
