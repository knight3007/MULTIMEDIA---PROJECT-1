using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace MP1.Library
{
    /// <summary>
    /// Starter vocabulary shipped in the build (StreamingAssets/StarterPacks/*.zip, made by make_starter_pack.py).
    /// On first launch each zip is unpacked into the player's ContentPacks folder, so a fresh install is never empty.
    /// A marker per zip means a pack the player deleted is not brought back.
    /// </summary>
    public static class StarterPacks
    {
        public static string Source => Path.Combine(Application.streamingAssetsPath, "StarterPacks");

        /// <summary>Unpacks zips not installed before; returns how many were unpacked. Safe to call on any thread.</summary>
        public static int Install(string source, string target)
        {
            if (!Directory.Exists(source)) return 0;
            Directory.CreateDirectory(target);
            int installed = 0;
            foreach (var zip in Directory.GetFiles(source, "*.zip"))
            {
                string marker = Path.Combine(target, ".starter_" + Path.GetFileNameWithoutExtension(zip));
                if (File.Exists(marker)) continue;
                string staging = Path.Combine(target, ".starter_tmp");
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                ZipFile.ExtractToDirectory(zip, staging);   // throws on entries that would escape the folder
                foreach (var dir in Directory.GetDirectories(staging))
                {
                    string dest = Path.Combine(target, Path.GetFileName(dir));
                    if (!Directory.Exists(dest)) Directory.Move(dir, dest);   // never overwrite the player's own folder
                }
                Directory.Delete(staging, true);
                File.WriteAllText(marker, "");
                installed++;
            }
            return installed;
        }
    }
}
