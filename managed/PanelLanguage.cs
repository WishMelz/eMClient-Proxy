using System;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

internal sealed class PanelLanguage
{
    private const string SettingsKey = @"Software\eMClient-Proxy";
    private string choice;
    private readonly CultureInfo systemCulture;

    internal PanelLanguage(CultureInfo systemCulture)
    {
        this.systemCulture = systemCulture;
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                choice = Normalize(key?.GetValue("Language") as string);
        }
        catch (Exception e) when (e is UnauthorizedAccessException || e is IOException || e is System.Security.SecurityException)
        { choice = "auto"; }
    }

    internal string Choice => choice;
    internal bool IsChinese => choice == "zh" || (choice == "auto" && systemCulture.TwoLetterISOLanguageName == "zh");
    internal string Code => IsChinese ? "zh" : "en";
    internal string Text(string zh, string en) => IsChinese ? zh : en;

    internal bool Select(string value)
    {
        choice = Normalize(value);
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                key.SetValue("Language", choice);
            return true;
        }
        catch (Exception e) when (e is UnauthorizedAccessException || e is IOException || e is System.Security.SecurityException)
        { return false; }
    }

    private static string Normalize(string value) => value == "en" || value == "zh" ? value : "auto";
}
