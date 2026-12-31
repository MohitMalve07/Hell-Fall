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
                EditorUserBuildSettings.buildAppBundle = wasBundle;
                UserBuildSettings.DebugSymbols.level = symbolLevel;
                UserBuildSettings.DebugSymbols.format = symbolFormat;
            }
        }

        private static string OutputPath() => $"{OutputFolder}/HellFall_{PlayerSettings.bundleVersion}_{PlayerSettings.Android.bundleVersionCode}.aab";
    }

    /// <summary>Unity can miss the vibration permission, which MobileHaptics needs through Java. The game shows no ads, so Analytics must not use the advertising ID.</summary>
    internal sealed class HellFallGradleProject : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        private const string ToolsNamespace = "http://schemas.android.com/tools";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            // Only the launcher manifest outranks the ones that the Firebase libraries bring with them.
            string path = Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(path);
            var root = manifest.DocumentElement;

            Add(root, "uses-permission", "android.permission.VIBRATE");
            foreach (string permission in new[] { "com.google.android.gms.permission.AD_ID", "android.permission.ACCESS_ADSERVICES_AD_ID", "android.permission.ACCESS_ADSERVICES_ATTRIBUTION" })
                Add(root, "uses-permission", permission).SetAttribute("node", ToolsNamespace, "remove");

            var application = root["application"];
            foreach (string setting in new[] { "google_analytics_adid_collection_enabled", "google_analytics_default_allow_ad_personalization_signals" })
                Add(application, "meta-data", setting).SetAttribute("value", AndroidNamespace, "false");
            manifest.Save(path);

            // Google's dependency tool writes the project path into a file:// address as it is, and Gradle rejects the space in it.
            string settings = Path.Combine(unityLibraryPath, "..", "settings.gradle");
            const string slashFix = ".replace(\"\\\\\", \"/\")";
            File.WriteAllText(settings, File.ReadAllText(settings).Replace(slashFix, slashFix + ".replace(\" \", \"%20\")"));
        }

        private static XmlElement Add(XmlElement parent, string tag, string name)
        {
            var node = parent.OwnerDocument.CreateElement(tag);
            node.SetAttribute("name", AndroidNamespace, name);
            parent.PrependChild(node);
            return node;
        }
    }
}
#endif
