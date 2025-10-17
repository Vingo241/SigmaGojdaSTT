using System;
using System.IO;
using System.Text.Json;
namespace CFG
{
    public static class ConfigManager
    {
        private static readonly string ConfigDir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory));

        private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
                }
                else
                {
                    MessageBox.Show("файл конфига не найден");
                }
            }
            catch (Exception ex) { Console.WriteLine($"ошибка при загрузке конфига: {ex.Message}"); }

            return new AppConfig();
        }

        public static void Save(AppConfig config)
        {
            try
            {
                if (!Directory.Exists(ConfigDir))
                    Directory.CreateDirectory(ConfigDir);

                var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex) { Console.WriteLine($"ошибка при сохранении конфига: {ex.Message}"); }
        }
    }

    public class AppConfig
    {
        public string VoskModelPath { get; set; } = "";
        public string WhisperModelPath { get; set; } = "";
        // public bool IsCudaOn { get; set; } = false;
        public int AutoSaveDelay { get; set; } = 0;

        public string LastAudioDir { get; set; }

        public string LastTxtDir { get; set; }

        public int pipelineMode { get; set; } = 0;

        public string SecondWhisperModelPath { get; set; } = "";

    }
}