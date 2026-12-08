using System;
using System.IO;
using DragonArena.V5;
using SnakeWarzIO;
using UnityEditor;
using UnityEngine;

namespace DragonArena.EditorTools
{
    public static class V5SelfTests
    {
        public static void RunAllIntegrationAndVerify()
        {
            V5SceneIntegrator.ApplyAll();
            RunEconomyIntegrationTest();
            PreviewBuild.ValidateQA();
            Debug.Log("V5_INTEGRATION_AND_VALIDATE_QA_PASS");
        }

        public static void BuildV5QaApk()
        {
            RunAllIntegrationAndVerify();
            var output = Environment.GetEnvironmentVariable("DRAGON_ARENA_V5_QA_APK");
            if (string.IsNullOrWhiteSpace(output)) output = @"C:\DA4\v5-work\Dragon-Arena-v5-QA.apk";
            if (!Path.IsPathRooted(output) || !output.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Expected absolute APK path.");
            if (File.Exists(output)) File.Delete(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            var prevVersion = PlayerSettings.bundleVersion;
            var prevCode = PlayerSettings.Android.bundleVersionCode;
            var prevBundle = EditorUserBuildSettings.buildAppBundle;
            var prevDev = EditorUserBuildSettings.development;
            var namedAndroid = UnityEditor.Build.NamedBuildTarget.Android;
            var prevDefines = PlayerSettings.GetScriptingDefineSymbols(namedAndroid);
            try
            {
                P13CombinedBuild.ApplySettings();
                if (!prevDefines.Contains("DRAGON_ARENA_QA_FIXTURE"))
                    PlayerSettings.SetScriptingDefineSymbols(namedAndroid,
                        string.IsNullOrEmpty(prevDefines) ? "DRAGON_ARENA_QA_FIXTURE" : prevDefines + ";DRAGON_ARENA_QA_FIXTURE");
                PlayerSettings.productName = "Dragon Arena";
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "io.dragonarena.unityqa");
                PlayerSettings.bundleVersion = "5.0.0-qa";
                PlayerSettings.Android.bundleVersionCode = 17;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.buildAppBundle = false;

                var scenes = new[] { "Init", "Menu", "Game", "Skins" };
                var scenePaths = Array.ConvertAll(scenes, s => "Assets/SnakeWarzIO/_Scenes/" + s + ".unity");
                var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenePaths,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded || !File.Exists(output))
                    throw new Exception("V5 QA APK build failed: " + report.summary.result);
                Debug.Log("V5_QA_APK_BUILT: " + output + " (" + new FileInfo(output).Length + " bytes)");
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(namedAndroid, prevDefines);
                PlayerSettings.bundleVersion = prevVersion;
                PlayerSettings.Android.bundleVersionCode = prevCode;
                EditorUserBuildSettings.buildAppBundle = prevBundle;
                EditorUserBuildSettings.development = prevDev;
                AssetDatabase.SaveAssets();
            }
        }

        public static void RunEconomyIntegrationTest()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");

            // Run P07 base self-test first
            DurablePrefs.RunIsolatedSelfTest();

            // Run V5 EconomyAuthority + V5EconomyStore integration self-test in isolated temp folder
            var tDurable = typeof(DurablePrefs);
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var fDir = tDurable.GetField("directory", flags);
            var fSeq = tDurable.GetField("sequence", flags);
            var fCom = tDurable.GetField("committed", flags);
            var fWork = tDurable.GetField("working", flags);
            var fBlk = tDurable.GetField("blocked", flags);

            var oldDir = fDir.GetValue(null);
            var oldSeq = fSeq.GetValue(null);
            var oldCom = fCom.GetValue(null);
            var oldWork = fWork.GetValue(null);
            var oldBlk = fBlk.GetValue(null);

            var temp = Path.Combine(Path.GetTempPath(), "dragon-arena-v5-econ-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
                fDir.SetValue(null, temp);
                fSeq.SetValue(null, 0L);
                fBlk.SetValue(null, false);
                fCom.SetValue(null, new System.Collections.Generic.Dictionary<string, string>());
                fWork.SetValue(null, new System.Collections.Generic.Dictionary<string, string>());

                // 1. Fresh profile starts with QuickPlay & Infinity only
                DurablePrefs.SetInt("PlayerCoins", 3000);
                DurablePrefs.Save();

                var store = new V5EconomyStore();
                var skins = new SkinCatalog(BuildSkins());
                var wheel = new WheelCatalog(new[]
                {
                    WheelPrize.NoPrize, WheelPrize.ZoomOut, WheelPrize.Magnet, WheelPrize.ScoreDouble,
                    WheelPrize.Speed, WheelPrize.Coins100, WheelPrize.Coins250, WheelPrize.Coins1000,
                    WheelPrize.NoPrize, WheelPrize.ZoomOut, WheelPrize.Magnet, WheelPrize.ScoreDouble,
                    WheelPrize.Speed, WheelPrize.Coins100, WheelPrize.Coins250, WheelPrize.Coins1000
                });
                var auth = new EconomyAuthority("local", store, store, skins, wheel);

                var s0 = store.Read("local");
                if (!s0.Owns(ModeCard.QuickPlay) || !s0.Owns(ModeCard.Infinity) ||
                    s0.Owns(ModeCard.BossHunt) || s0.Owns(ModeCard.Ghetto) || s0.Owns(ModeCard.BattleRoyale))
                    throw new Exception("Fresh mode access mismatch.");

                // 2. Unlock Boss Hunt (500 coins)
                var r1 = auth.Execute(new EconomyCommand("local", "m1", s0.Revision, EconomyOperation.UnlockMode, mode: ModeCard.BossHunt, quote: 500));
                if (r1.Status != EconomyStatus.Committed || r1.State.Coins != 2500 || !r1.State.Owns(ModeCard.BossHunt))
                    throw new Exception("Mode unlock failed.");

                // 3. Duplicate command is idempotent
                var rDup = auth.Execute(new EconomyCommand("local", "m1", s0.Revision, EconomyOperation.UnlockMode, mode: ModeCard.BossHunt, quote: 500));
                if (rDup.Status != EconomyStatus.Duplicate || rDup.State.Coins != 2500)
                    throw new Exception("Mode unlock duplicate idempotency failed.");

                // 4. Buy & Equip Skin 3 (2000 coins)
                var r2 = auth.Execute(new EconomyCommand("local", "sk1", r1.State.Revision, EconomyOperation.BuySkin, skin: "skin_3", quote: 2000));
                if (r2.Status != EconomyStatus.Committed || r2.State.Coins != 500 || !r2.State.Owns("skin_3"))
                    throw new Exception("BuySkin failed.");

                var r3 = auth.Execute(new EconomyCommand("local", "eq1", r2.State.Revision, EconomyOperation.EquipSkin, skin: "skin_3"));
                if (r3.Status != EconomyStatus.Committed || r3.State.Equipped != "skin_3")
                    throw new Exception("EquipSkin failed.");

                // 5. Buy ZoomOut (500 coins) & reject unknown Speed price
                var r4 = auth.Execute(new EconomyCommand("local", "b1", r3.State.Revision, EconomyOperation.BuyBooster, booster: HudBooster.ZoomOut, quote: 500));
                if (r4.Status != EconomyStatus.Committed || r4.State.Coins != 0 || r4.State.Count(HudBooster.ZoomOut) != 1)
                    throw new Exception("BuyBooster failed.");

                var rBadSpeed = auth.Execute(new EconomyCommand("local", "b2", r4.State.Revision, EconomyOperation.BuyBooster, booster: HudBooster.Speed, quote: 100));
                if (rBadSpeed.Status != EconomyStatus.Rejected)
                    throw new Exception("Unknown Speed price was not rejected.");

                // 6. SettleMatch exactly-once
                store.StageMatchAward(new MatchAward("match-abc", 150, 75, 420, 1, 90, 3, 25, false, ModeCard.QuickPlay, 1, 3));
                var r5 = auth.Execute(new EconomyCommand("local", "match:match-abc", r4.State.Revision, EconomyOperation.SettleMatch));
                if (r5.Status != EconomyStatus.Committed || r5.State.Coins != 150 || r5.State.Xp != 75 || r5.State.BestScore != 420)
                    throw new Exception("SettleMatch failed.");

                var r5Dup = auth.Execute(new EconomyCommand("local", "match:match-abc", r4.State.Revision, EconomyOperation.SettleMatch));
                if (r5Dup.Status != EconomyStatus.Duplicate || r5Dup.State.Coins != 150)
                    throw new Exception("SettleMatch duplicate was not idempotent.");

                // 7. Re-read from disk verifies atomic persistence of all fields & receipts
                var reloaded = store.Read("local");
                if (reloaded.Coins != 150 || reloaded.Xp != 75 || reloaded.BestScore != 420 ||
                    reloaded.Equipped != "skin_3" || !reloaded.Owns(ModeCard.BossHunt) ||
                    reloaded.Count(HudBooster.ZoomOut) != 1)
                    throw new Exception("Reloaded V5 economy state mismatch.");

                Debug.Log("V5_ECONOMY_INTEGRATION_TEST_PASS");
            }
            finally
            {
                fDir.SetValue(null, oldDir);
                fSeq.SetValue(null, oldSeq);
                fCom.SetValue(null, oldCom);
                fWork.SetValue(null, oldWork);
                fBlk.SetValue(null, oldBlk);
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        private static SkinDefinition[] BuildSkins()
        {
            var list = new SkinDefinition[SkinManager.SkinCount];
            for (int i = 0; i < SkinManager.SkinCount; i++)
                list[i] = new SkinDefinition("skin_" + i, "head_" + i, "body_" + i, SkinManager.SkinPrice(i));
            return list;
        }
    }
}
