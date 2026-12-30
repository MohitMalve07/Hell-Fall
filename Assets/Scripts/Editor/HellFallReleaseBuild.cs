#if UNITY_ANDROID
using System.IO;
using System.Xml;
using Unity.Android.Types;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HellFall.Editor
{
    /// <summary>Builds the signed app bundle (.aab) for Google Play. The upload key and its passwords stay in Unity's own Publishing Settings.</summary>
    public static class HellFallReleaseBuild
    {
        private const string OutputFolder = "Builds/GooglePlay";

        [MenuItem("Hell Fall/Build Google Play Bundle")]
        public static void BuildFromMenu()
        {
            string path = BuildSigned();
            EditorUtility.RevealInFinder(path);
        }

        /// <summary>Google Play refuses a version code it has seen before, so a code that already has a bundle here is raised by one.</summary>
        public static string BuildSigned()
        {
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new BuildFailedException("Set the upload key and type its two passwords in Project Settings > Player > Android > Publishing Settings. Unity forgets the passwords each time it closes.");

            while (File.Exists(OutputPath())) PlayerSettings.Android.bundleVersionCode++;
            AssetDatabase.SaveAssets();
            return Build(OutputPath());
        }

        public static string Build(string path)
        {
            bool wasBundle = EditorUserBuildSettings.buildAppBundle;
            var symbolLevel = UserBuildSettings.DebugSymbols.level;
            var symbolFormat = UserBuildSettings.DebugSymbols.format;
            try
            {
                HellFallAndroidPermissions.Offline = true;
                EditorUserBuildSettings.buildAppBundle = true;
                // Symbols inside the bundle let Play Console show readable crash reports; players do not download them.
                UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.SymbolTable;
                UserBuildSettings.DebugSymbols.format = DebugSymbolFormat.IncludeInBundle;

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { StudioIntroBuilder.IntroScenePath, StudioIntroBuilder.MainScenePath },
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    locationPathName = path,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Google Play bundle {report.summary.result} with {report.summary.totalErrors} errors.");
                Debug.Log($"[ReleaseBuild] {path} (version {PlayerSettings.bundleVersion}, code {PlayerSettings.Android.bundleVersionCode})");
                return path;
            }
            finally
            {
                HellFallAndroidPermissions.Offline = false;
                EditorUserBuildSettings.buildAppBundle = wasBundle;
                UserBuildSettings.DebugSymbols.level = symbolLevel;
                UserBuildSettings.DebugSymbols.format = symbolFormat;
            }
        }

        private static string OutputPath() => $"{OutputFolder}/HellFall_{PlayerSettings.bundleVersion}_{PlayerSettings.Android.bundleVersionCode}.aab";
    }

    /// <summary>Unity guesses permissions from the code it finds. It can miss vibration, which MobileHaptics calls through Java, and it adds internet access that the game does not use.</summary>
    internal sealed class HellFallAndroidPermissions : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        /// <summary>Set for Google Play bundles. An ad SDK brings its own internet permission, so this does not block ads later.</summary>
        public static bool Offline;

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string path = Path.Combine(unityLibraryPath, "src/main/AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(path);
            SetPermission(manifest, "android.permission.VIBRATE", true);
            if (Offline) SetPermission(manifest, "android.permission.INTERNET", false);
            manifest.Save(path);
        }

        private static void SetPermission(XmlDocument manifest, string permission, bool wanted)
        {
            XmlElement found = null;
            foreach (XmlElement node in manifest.GetElementsByTagName("uses-permission"))
                if (node.GetAttribute("name", AndroidNamespace) == permission) found = node;

            if (!wanted) found?.ParentNode.RemoveChild(found);
            else if (found == null)
            {
                var node = manifest.CreateElement("uses-permission");
                node.SetAttribute("name", AndroidNamespace, permission);
                manifest.DocumentElement.PrependChild(node);
            }
        }
    }
}
#endif
