// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.IO;

namespace LEHA.ClipSheet.Data;

public static class AppPaths
{
    public static bool IsPortableMode => File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.txt"));

    public static string DataDirectory
    {
        get
        {
            var dir = IsPortableMode
                ? Path.Combine(AppContext.BaseDirectory, "data")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LEHA ClipSheet");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string DatabasePath => Path.Combine(DataDirectory, "clipsheet.db");
    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string ImagesDirectory
    {
        get
        {
            var dir = Path.Combine(DataDirectory, "images");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string UpdatesDirectory
    {
        get
        {
            var dir = Path.Combine(DataDirectory, "updates");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
