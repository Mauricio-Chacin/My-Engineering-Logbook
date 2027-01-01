using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace MyEngineeringLogbook.Logbook.Text;

/// <summary>The spell checker that comes with Windows (spellcheck.h). Use it from one thread.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class WindowsSpeller : IDisposable
{
    private readonly IFactory _factory;
    private readonly IChecker _checker;

    public WindowsSpeller(string language)
    {
        _factory = (IFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"), true));
        if (!_factory.IsSupported(language)) throw new NotSupportedException($"Windows has no {language} dictionary");
        _checker = _factory.CreateSpellChecker(language);
    }

    public bool IsRight(string word)
    {
        IErrors errors = _checker.Check(word);
        bool right = errors.Next(out object error) != 0;      // S_FALSE: no errors
        if (error != null) Marshal.ReleaseComObject(error);
        Marshal.ReleaseComObject(errors);
        return right;
    }

    public string[] Suggest(string word, int most)
    {
        IEnumString all = _checker.Suggest(word);
        var list = new List<string>();
        var one = new string[1];
        while (list.Count < most && all.Next(1, one, IntPtr.Zero) == 0) list.Add(one[0]);
        Marshal.ReleaseComObject(all);
        return list.ToArray();
    }

    public void Dispose()
    {
        Marshal.ReleaseComObject(_checker);
        Marshal.ReleaseComObject(_factory);
    }

    // Only the first functions of each interface are written here: the ones we call.

    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFactory
    {
        IEnumString GetSupportedLanguages();
        [return: MarshalAs(UnmanagedType.Bool)] bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string language);
        IChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string language);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IChecker
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetLanguageTag();
        IErrors Check([MarshalAs(UnmanagedType.LPWStr)] string text);
        IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
    }

    [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IErrors
    {
        [PreserveSig] int Next([MarshalAs(UnmanagedType.IUnknown)] out object error);
    }
}
