using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SEModelBatchExporter.Core;
using SEModelBatchExporter.IO;
using SEModelBatchExporter.Processing;

namespace SEModelBatchExporter
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Advanced SEModel/SEAnim Batch Pipeline ===");

            string handsFolder;
            string weaponFolder;
            string animFolder;
            string baseOutputDir = Environment.CurrentDirectory;

            // CLI arguments parsing mapping matrix
            if (args.Length >= 3)
            {
                handsFolder = args[0].Trim('"', ' ');
                weaponFolder = args[1].Trim('"', ' ');
                animFolder = args[2].Trim('"', ' ');
                Console.WriteLine("[INFO] Core paths supplied via command line arguments.");

                if (args.Length >= 4)
                {
                    baseOutputDir = args[3].Trim('"', ' ');
                    Console.WriteLine($"[INFO] Target base export path customized to: {baseOutputDir}");
                }
            }
            else
            {
                // Fallback to interactive console input queries if no args passed
                Console.WriteLine("[INFO] No CLI arguments detected. Entering interactive path selection.");

                Console.Write("Enter path to Viewhands folder: ");
                handsFolder = Console.ReadLine()?.Trim('"', ' ') ?? "";

                Console.Write("Enter path to Weapon folder: ");
                weaponFolder = Console.ReadLine()?.Trim('"', ' ') ?? "";

                Console.Write("Enter path to Animations folder: ");
                animFolder = Console.ReadLine()?.Trim('"', ' ') ?? "";

                Console.Write("Enter path to Base Output Directory (Leave blank to use current folder): ");
                string customOut = Console.ReadLine()?.Trim('"', ' ') ?? "";
                if (!string.IsNullOrEmpty(customOut)) baseOutputDir = customOut;
            }

            Console.WriteLine($"\n-> Viewhands path: {handsFolder}");
            Console.WriteLine($"-> Weapon path:    {weaponFolder}");
            Console.WriteLine($"-> Anims path:     {animFolder}");

            if (!Directory.Exists(handsFolder) || !Directory.Exists(weaponFolder))
            {
                Console.WriteLine("\nError: One or more target model directory paths do not exist.");
                return;
            }

            // Clean string identifiers (e.g. viewmodel_ump45 -> ump45)
            string weaponDirName = Path.GetFileName(weaponFolder);
            string guntype = weaponDirName.StartsWith("viewmodel_", StringComparison.OrdinalIgnoreCase)
                ? weaponDirName.Substring("viewmodel_".Length)
                : weaponDirName;

            string handsDirName = Path.GetFileName(handsFolder);
            string handstype = handsDirName.StartsWith("viewhands_", StringComparison.OrdinalIgnoreCase)
                ? handsDirName.Substring("viewhands_".Length)
                : handsDirName;

            string targetFolder = Path.Combine(baseOutputDir, $"{guntype}_{handstype}");
            try
            {
                Directory.CreateDirectory(targetFolder);
                Console.WriteLine($"-> Export Directory: {targetFolder}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: Failed to construct export directory tree. {ex.Message}");
                return;
            }

            string outputGlbPath = Path.Combine(targetFolder, $"{guntype}_{handstype}.glb");
            string triggersPath = Path.Combine(targetFolder, $"{guntype}_animation_triggers.txt");
            string jsonMapPath = Path.Combine(targetFolder, $"{guntype}_animation_map.json");

            try
            {
                // Load model files sequentially
                Console.WriteLine("[1/5] Scanning and parsing SEModel collections...");
                var handsModels = LoadAllModelsFromFolder(handsFolder);
                var weaponModels = LoadAllModelsFromFolder(weaponFolder);

                if (!handsModels.Any() || !weaponModels.Any())
                {
                    Console.WriteLine("Error: Ensure both folders contain at least one valid .semodel file.");
                    return;
                }

                // Gather filtered animation files
                Console.WriteLine($"\n[2/5] Filtering animations containing weapon keyword: \"{guntype}\"");
                var animations = new List<SEAnim>();

                if (Directory.Exists(animFolder))
                {
                    var animFiles = Directory.GetFiles(animFolder, "*.seanim", SearchOption.AllDirectories)
                        .Where(file => Path.GetFileName(file).Contains(guntype, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    Console.WriteLine($"  Found {animFiles.Count} matching animation tracks to parse.");
                    foreach (var file in animFiles)
                    {
                        try
                        {
                            animations.Add(AssetParser.LoadAnimation(file));
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"  Warning: Skipping corrupted animation file: {Path.GetFileName(file)} ({ex.Message})");
                        }
                    }
                }

                WriteNotetrackFile(animations, triggersPath);
                WriteAnimationMapJson(animations, jsonMapPath);

                // Run Armature Merger Engine
                Console.WriteLine("\n[3/5] Compiling skeletal bone graphs & establishing attachments...");
                var combinedArmature = ArmatureMerger.Merge(handsModels, weaponModels);

                // Bake binary GLB layout data
                Console.WriteLine("\n[4/5] Constructing mesh buffers and fetching runtime materials...");
                GLBExporter.Export(handsModels, weaponModels, combinedArmature, animations, handsFolder, weaponFolder, outputGlbPath);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\n[5/5] Success!");
                Console.WriteLine($"-> Asset file saved to: {outputGlbPath}");
                Console.WriteLine($"-> Audio/Action triggers mapped to: {triggersPath}");
                Console.WriteLine($"-> JSON animation map saved to: {jsonMapPath}");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\nExecution Failed: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
                Console.ResetColor();
            }
        }

        private static List<SEModel> LoadAllModelsFromFolder(string folderPath)
        {
            var models = new List<SEModel>();
            var files = Directory.GetFiles(folderPath, "*.semodel", SearchOption.TopDirectoryOnly);
            foreach (var file in files)
            {
                Console.WriteLine($"  Found model asset: {Path.GetFileName(file)}");
                models.Add(AssetParser.LoadModel(file));
            }
            return models;
        }

        private static void WriteNotetrackFile(List<SEAnim> animations, string outputPath)
        {
            using (var writer = new StreamWriter(outputPath))
            {
                writer.WriteLine("=========================================================");
                writer.WriteLine("             ANIMATION TRIGGER TIMESTAMPS               ");
                writer.WriteLine("=========================================================");
                foreach (var anim in animations)
                {
                    writer.WriteLine($"\nAnimation Track: {anim.Name} ({anim.Framerate} FPS)");
                    if (!anim.Notes.Any()) { writer.WriteLine("  [No internal script triggers embedded]"); continue; }
                    foreach (var note in anim.Notes.OrderBy(n => n.Frame))
                    {
                        double seconds = note.Frame / anim.Framerate;
                        TimeSpan t = TimeSpan.FromSeconds(seconds);
                        writer.WriteLine($"  [{t.Minutes:D2}:{t.Seconds:D2}.{t.Milliseconds:D3}] (Frame {note.Frame,4}): {note.Name}");
                    }
                }
            }
        }

        private static void WriteAnimationMapJson(List<SEAnim> animations, string outputPath)
        {
            var animationMap = new Dictionary<string, string>();
            int counter = 1;

            foreach (var anim in animations.OrderBy(a => a.Name))
            {
                animationMap[$"animation {counter}"] = anim.Name;
                counter++;
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            string jsonString = JsonSerializer.Serialize(animationMap, options);
            File.WriteAllText(outputPath, jsonString);
        }
    }
}