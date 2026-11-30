using System.IO;
using System.Reflection;
using System.Windows;
using AMCore.Application;
using Microsoft.Win32;

namespace AMCore.Desktop;

internal static class LicenseActivation
{
    internal static string? Open(string folder)
    {
        var key = typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(x => x.Key == "PublisherKey").Value;
        if (string.IsNullOrWhiteSpace(key)) return "Entwicklungsfassung";
        var saved = Path.Combine(folder, "firma.amlicense");
        if (File.Exists(saved))
        {
            try { return Read(saved, key).License.Organization; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Gespeicherte Firmenlizenz prüfen"); }
        }
        var dialog = new OpenFileDialog { Title = "AMCore aktivieren · Firmenlizenz auswählen", Filter = "AMCore-Firmenlizenz|*.amlicense" };
        while (dialog.ShowDialog() == true)
        {
            try
            {
                var (license, bytes) = Read(dialog.FileName, key);
                var temporary = Path.Combine(folder, Guid.NewGuid() + ".tmp");
                try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, saved, true); }
                finally { File.Delete(temporary); }
                return license.Organization;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Aktivierung fehlgeschlagen"); }
        }
        return null;
    }

    private static (CompanyLicense License, byte[] Bytes) Read(string path, string key)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 16384) throw new InvalidDataException("Lizenzdatei zu groß.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return (CompanyLicense.Verify(bytes, key), bytes);
    }
}
