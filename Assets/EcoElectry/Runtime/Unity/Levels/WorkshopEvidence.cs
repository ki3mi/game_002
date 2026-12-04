using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal readonly struct WorkshopEvidence
    {
        [Serializable]
        private sealed class Details
        {
            public string subject;
            public string scene;
            public string clock;
        }

        internal readonly string FilePath, Subject, Scene, Clock;
        internal readonly DateTime Taken;
        internal string Number => Path.GetFileNameWithoutExtension(FilePath).Replace("Evidencia-","");

        private WorkshopEvidence(string file,Details details)
        {
            FilePath = file;
            Subject = IsKnown(details?.subject) ? details.subject : null;
            Scene = details?.scene;
            Clock = details?.clock;
            Taken = File.GetLastWriteTime(file);
        }

        internal static string DisplayName(string subject) => subject switch
        {
            "vigia" => "El Vigía",
            "susurrador" => "Susurrador",
            "parca" => "Parca",
            _ => null
        };

        internal static bool IsKnown(string subject) => DisplayName(subject) != null;

        internal static List<WorkshopEvidence> Read(string folder = null)
        {
            folder ??= WorkshopRecorder.EvidenceRoot;
            var result = new List<WorkshopEvidence>();
            try
            {
                if (Directory.Exists(folder))
                    foreach (string path in Directory.EnumerateFiles(folder,"Evidencia-*.png",SearchOption.AllDirectories))
                        result.Add(new WorkshopEvidence(path,ReadDetails(path)));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            result.Sort((a,b) => b.Taken.CompareTo(a.Taken));
            return result;
        }

        private static Details ReadDetails(string file)
        {
            try
            {
                string sidecar = Path.ChangeExtension(file,".m01");
                return File.Exists(sidecar) && new FileInfo(sidecar).Length < 4096
                    ? JsonUtility.FromJson<Details>(File.ReadAllText(sidecar)) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        internal static bool TryWriteDetails(string file,string subject,string scene,string clock)
        {
            var details = new Details { subject = IsKnown(subject) ? subject : "", scene = scene, clock = clock };
            try
            {
                File.WriteAllText(Path.ChangeExtension(file,".m01"),JsonUtility.ToJson(details));
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal Texture2D LoadPortrait()
        {
            Texture2D texture = null;
            try
            {
                var info = new FileInfo(FilePath);
                if (!info.Exists || info.Length == 0 || info.Length > 32 * 1024 * 1024) return null;
                texture = new Texture2D(2,2,TextureFormat.RGB24,false);
                if (texture.LoadImage(File.ReadAllBytes(FilePath),true)) return texture;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (texture != null) UnityEngine.Object.Destroy(texture);
            return null;
        }
    }
}
