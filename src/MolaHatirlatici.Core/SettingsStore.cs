using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MolaHatirlatici.Core;

/// <summary>Ayarları JSON olarak saklar (varsayılan: %APPDATA%\MolaHatirlatici\settings.json).</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // Elle açıldığında Türkçe karakterler kaçış koduna çevrilmeden okunabilir dursun.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public SettingsStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MolaHatirlatici",
            "settings.json"))
    {
    }

    public SettingsStore(string path) => _path = path;

    /// <summary>Kayıtlı ayarları okur; dosya yoksa ya da bozuksa null döner.</summary>
    public AppSettings? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            settings?.Normalize();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Ayarları önce geçici dosyaya yazıp sonra taşır; yarım kalmış dosya oluşmaz.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tempPath = _path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempPath, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kaydedilemezse uygulama çalışmaya devam eder; yalnızca ayarlar bir sonraki açılışa taşınmaz.
        }
    }
}
