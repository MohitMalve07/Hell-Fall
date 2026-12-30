using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HellFall.Tests.EditMode
{
    public class HellFallBrandingTests
    {
        [Test]
        public void UnitySplashLogo_IsDisabled_AndCompanyIs48BitStudios()
        {
            Assert.IsFalse(PlayerSettings.SplashScreen.show, "Default Unity splash screen must stay disabled.");
            Assert.IsFalse(PlayerSettings.SplashScreen.showUnityLogo, "Made with Unity logo must stay disabled.");
            Assert.AreEqual("48Bit Studios", PlayerSettings.companyName, "Company name must be updated to 48Bit Studios.");
            Assert.AreEqual("com.hellfall.game", PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));
        }

        [Test]
        public void BuildSettings_StartsWithStudioIntro_ThenHellFall()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.GreaterOrEqual(scenes.Length, 2, "Build settings must include StudioIntro and HellFall.");
            Assert.IsTrue(scenes[0].enabled);
            Assert.AreEqual("Assets/Scenes/StudioIntro.unity", scenes[0].path);
            Assert.IsTrue(scenes[1].enabled);
            Assert.AreEqual("Assets/Scenes/HellFall.unity", scenes[1].path);
        }

        [Test]
        public void StudioIntroScene_HasAllBrandingSpritesAndAudioWired()
        {
            var prevPath = EditorSceneManager.GetActiveScene().path;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/StudioIntro.unity", OpenSceneMode.Single);
                var ctrl = Object.FindAnyObjectByType<StudioIntroController>();
                Assert.IsNotNull(ctrl, "StudioIntroController must exist in StudioIntro.unity.");

                var so = new SerializedObject(ctrl);
                Assert.AreEqual("HellFall", so.FindProperty("nextSceneName").stringValue);
                Assert.IsNotNull(so.FindProperty("audioSource").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("stingClip").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("wrenchArmImage").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("emulatorArmImage").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("emblemImage").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("wordmarkImage").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("dividerImage").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("presentsImage").objectReferenceValue);
                Assert.AreEqual(6, so.FindProperty("flareFrames").arraySize);
                Assert.AreEqual(4, so.FindProperty("guideTicks").arraySize);
            }
            finally
            {
                if (!string.IsNullOrEmpty(prevPath) && prevPath != "Assets/Scenes/StudioIntro.unity")
                    EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
            }
        }
    }
}
