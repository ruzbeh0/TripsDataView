using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TripsDataView
{
    public class Utils
    {
        public static void createAndDeleteFiles(string fileName, string header, string fileNamePattern)
        {
            WriteAndPrune(fileName, header, fileNamePattern, Mod.setting.numOutputs);
        }

        internal static void WriteAndPrune(string fileName, string header, string fileNamePattern, int maxFiles)
        {
            WriteAllTextAtomically(fileName, header + Environment.NewLine);

            // Get the files
            DirectoryInfo info = new DirectoryInfo(Mod.outputPath);
            FileInfo[] files = info.GetFiles(fileNamePattern + "*");

            // Sort by creation-time descending 
            Array.Sort(files, delegate (FileInfo f1, FileInfo f2)
            {
                return f1.CreationTime.CompareTo(f2.CreationTime);
            });

            while (files.Length > Math.Max(1, maxFiles))
            {
                Mod.log.Info($"Deleting: {files[0].FullName}");
                File.Delete(files[0].FullName);

                // Get the files
                info = new DirectoryInfo(Mod.outputPath);
                files = info.GetFiles(fileNamePattern + "*");

                // Sort by creation-time descending 
                Array.Sort(files, delegate (FileInfo f1, FileInfo f2)
                {
                    return f1.CreationTime.CompareTo(f2.CreationTime);
                });
            }
        }

        public static void deleteTransientFiles(string fileNamePattern)
        {
            if (!Directory.Exists(Mod.outputPath))
            {
                return;
            }

            DeleteFiles(fileNamePattern + "*.corrupt-*");
            DeleteFiles(fileNamePattern + "*.tmp");
        }

        private static void DeleteFiles(string searchPattern)
        {
            FileInfo[] files = new DirectoryInfo(Mod.outputPath).GetFiles(searchPattern);
            for (int i = 0; i < files.Length; i++)
            {
                try
                {
                    files[i].Delete();
                }
                catch
                {
                }
            }
        }

        private static void WriteAllTextAtomically(string fileName, string contents)
        {
            string directory = Path.GetDirectoryName(fileName);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempFileName = Path.Combine(
                string.IsNullOrEmpty(directory) ? "." : directory,
                Path.GetFileName(fileName) + "." + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                File.WriteAllText(tempFileName, contents, Encoding.UTF8);

                if (File.Exists(fileName))
                {
                    File.Replace(tempFileName, fileName, null);
                }
                else
                {
                    File.Move(tempFileName, fileName);
                }
            }
            finally
            {
                if (File.Exists(tempFileName))
                {
                    File.Delete(tempFileName);
                }
            }
        }
    }
}
