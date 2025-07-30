using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Maui.Storage;
using System.Linq;

namespace HMI_TemperatureControl
{
    public static class ProfileManager
    {
        public static List<Profile> Profiles { get; private set; } = new();

        public static void LoadProfiles()
        {
            try
            {
                string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "profiles.json");
                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    Profiles = JsonSerializer.Deserialize<List<Profile>>(json) ?? new List<Profile>();
                    
                    // Po načítaní priradíme farby všetkým premenným
                    foreach (var profile in Profiles)
                    {
                        foreach (var plc in profile.PLCs)
                        {
                            PLCConfig.AssignUniqueColors(plc.Variables);
                        }
                    }
                }
                else
                {
                    Profiles = new List<Profile>();
                }
            }
            catch
            {
                Profiles = new List<Profile>();
            }
        }

        public static void SaveProfiles()
        {
            try
            {
                // Pred uložením aktualizujeme farby
                foreach (var profile in Profiles)
                {
                    foreach (var plc in profile.PLCs)
                    {
                        PLCConfig.AssignUniqueColors(plc.Variables);
                    }
                }

                string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "profiles.json");
                string json = JsonSerializer.Serialize(Profiles, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(filePath, json);
            }
            catch
            {
                // Could log or handle file write errors if needed
            }
        }

        // Utility to find a profile by name
        public static Profile? GetProfile(string name)
        {
            return Profiles.FirstOrDefault(p => p.Name == name);
        }
    }
}
