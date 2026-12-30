using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HellFall.Tests.PlayMode
{
    public class HellFallStudioIntroTests
    {
        [UnityTest]
        public IEnumerator StudioIntro_AnimatesAndTransitionsCleanlyIntoHellFallMainMenu()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/StudioIntro.unity", LoadSceneMode.Single);
            yield return null;

            var ctrl = Object.FindAnyObjectByType<StudioIntroController>();
            Assert.IsNotNull(ctrl, "StudioIntroController must load in StudioIntro.unity.");

            // Let the intro run past the 1.40s emblem lock-in impact so audio & visual reveal execute
            float deadline = Time.realtimeSinceStartup + 2.2f;
            while (ctrl != null && ctrl.Elapsed < 1.75f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.IsNotNull(ctrl, "Intro must still be active during reveal.");
            Assert.GreaterOrEqual(ctrl.Elapsed, 1.60f, "Intro timeline must advance cleanly.");

            // Verify clean skip transition straight into HellFall MainMenu
            ctrl.RequestSkip();

            float transDeadline = Time.realtimeSinceStartup + 5.0f;
            while (SceneManager.GetActiveScene().name != "HellFall" && Time.realtimeSinceStartup < transDeadline)
            {
                yield return null;
            }

            Assert.AreEqual("HellFall", SceneManager.GetActiveScene().name, "StudioIntro must transition into HellFall scene.");
            yield return null;

            var gm = Object.FindAnyObjectByType<GameManager>();
            Assert.IsNotNull(gm, "GameManager must initialize in HellFall.");
            Assert.AreEqual(GameState.MainMenu, gm.CurrentState, "HellFall must enter MainMenu cleanly after intro.");
        }
    }
}
