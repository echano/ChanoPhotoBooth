using System;
using System.IO;
using System.Text.Json;

namespace ChanoPhotoBooth.Models
{
    public class AppConfig
    {
        public string AwsAccessKey { get; set; } = string.Empty;
        public string AwsSecretKey { get; set; } = string.Empty;
        public string AwsBucketName { get; set; } = "chanophoto-completed-photos";
        public string AwsRegion { get; set; } = "us-east-2";
        public string DesignsFolder { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Designs");
        public string PrinterName { get; set; } = "DNP QW410";

        public static AppConfig Load()
        {
            var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
            
            if (File.Exists(configPath))
            {
                try
                {
                    var json = File.ReadAllText(configPath);
                    var config = JsonSerializer.Deserialize<AppConfig>(json);
                    if (config != null)
                        return config;
                }
                catch
                {
                    // If loading fails, return default
                }
            }

            // Return default config (credentials should be set in appsettings.json)
            return new AppConfig
            {
                AwsAccessKey = string.Empty,
                AwsSecretKey = string.Empty,
                AwsBucketName = "chanophoto-completed-photos",
                AwsRegion = "us-east-2"
            };
        }

        public void Save()
        {
            var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
        }
    }
}

