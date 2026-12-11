using System;
using System.IO;
using FarmLand.Empire.Networking;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmLand.Empire.Editor
{
    public static class PilotBuild
    {
        public static void Build() => BuildPlayer(false);

        public static void BuildRelease() => BuildPlayer(true);

        public static void BuildStaging() => BuildSignedRelease();

        public static void BuildSignedRelease() => BuildPlayer(true, signed: true);

        private static void BuildPlayer(bool release, bool signed = false)
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run the build from Unity batch mode.");

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string outputName = target switch
            {
                BuildTarget.WebGL => "web",
                BuildTarget.Android => release ? "FarmLandEmpire.aab" : "FarmLandPilot.apk",
                BuildTarget.iOS => "ios-xcode",
                _ => throw new InvalidOperationException("Pass -buildTarget WebGL, Android, or iOS."),
            };
            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                throw new InvalidOperationException($"Install Unity build support for {target}.");

            string apiOrigin = Required("FARMLAND_API_ORIGIN");
            if (!Uri.TryCreate(apiOrigin, UriKind.Absolute, out Uri origin))
                throw new InvalidOperationException("FARMLAND_API_ORIGIN must be an absolute origin.");
            _ = new StarterFarmApi(origin);
            if (release && (origin.Scheme != Uri.UriSchemeHttps || origin.IsLoopback))
                throw new InvalidOperationException("Release builds require a non-loopback HTTPS API origin.");
            string firebaseKey = Required("FARMLAND_FIREBASE_WEB_API_KEY");
            string mapsKey = target == BuildTarget.WebGL
                ? Environment.GetEnvironmentVariable("FARMLAND_GOOGLE_MAPS_BROWSER_KEY")?.Trim() ?? ""
                : "";

            string authDomain = signed ? Required("FARMLAND_FIREBASE_AUTH_DOMAIN")
                : Environment.GetEnvironmentVariable("FARMLAND_FIREBASE_AUTH_DOMAIN")?.Trim() ?? "";
            var group = BuildPipeline.GetBuildTargetGroup(target);
            var namedTarget = UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(group);
            string previousIdentifier = PlayerSettings.GetApplicationIdentifier(namedTarget);
            bool previousCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            string previousKeystore = PlayerSettings.Android.keystoreName;
            string previousKeystorePass = PlayerSettings.Android.keystorePass;
            string previousAlias = PlayerSettings.Android.keyaliasName;
            string previousAliasPass = PlayerSettings.Android.keyaliasPass;

            string runId = Guid.NewGuid().ToString("N");
            string buildType = release ? "Release" : "Pilot";
            string generatedName = "_FarmLandBuild_" + runId;
            string generatedPath = "Assets/" + generatedName;
            string scenePath = generatedPath + "/FarmLand.unity";
            string buildRoot = Path.GetFullPath(Path.Combine("Builds", buildType, target.ToString(), runId));
            Directory.CreateDirectory(buildRoot);

            string previousWebTemplate = PlayerSettings.WebGL.template;
            bool previousBundleSetting = EditorUserBuildSettings.buildAppBundle;
            try
            {
                if (signed && target != BuildTarget.WebGL)
                    PlayerSettings.SetApplicationIdentifier(namedTarget, Required("FARMLAND_APP_ID"));
                if (signed && target == BuildTarget.Android)
                {
                    string keystore = Required("FARMLAND_ANDROID_KEYSTORE");
                    if (!Path.IsPathRooted(keystore) || !File.Exists(keystore))
                        throw new InvalidOperationException("Configure an absolute Android signing keystore on the runner.");
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = RequiredSecret("FARMLAND_ANDROID_KEYSTORE_PASSWORD");
                    PlayerSettings.Android.keyaliasName = Required("FARMLAND_ANDROID_KEY_ALIAS");
                    PlayerSettings.Android.keyaliasPass = RequiredSecret("FARMLAND_ANDROID_KEY_PASSWORD");
                }

                string folderGuid = AssetDatabase.CreateFolder("Assets", generatedName);
                if (string.IsNullOrEmpty(folderGuid))
                    throw new IOException("Could not create a temporary scene folder.");

                StarterFarmSceneMenu.CreateAt(scenePath, controller =>
                {
                    controller.FindProperty("apiOrigin").stringValue = origin.GetLeftPart(UriPartial.Authority);
                    controller.FindProperty("firebaseWebApiKey").stringValue = firebaseKey;
                    controller.FindProperty("firebaseAuthDomain").stringValue = authDomain;
                    controller.FindProperty("googleMapsBrowserKey").stringValue = mapsKey;
                    controller.ApplyModifiedPropertiesWithoutUndo();
                    if (release) PhaseThreeAcceptance.VerifyFarmScene(controller);
                });
                if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = release;
                if (target == BuildTarget.WebGL) PlayerSettings.WebGL.template = "PROJECT:FarmLand";

                string outputPath = Path.Combine(buildRoot, outputName);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    target = target,
                    scenes = new[] { scenePath },
                    locationPathName = outputPath,
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"FarmLand {buildType} build failed for {target}: {report.summary.result}.");

                Debug.Log($"FarmLand {buildType} build ready at {outputPath}");
            }
            finally
            {
                if (signed && target != BuildTarget.WebGL)
                    PlayerSettings.SetApplicationIdentifier(namedTarget, previousIdentifier);
                if (target == BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
                    if (signed)
                    {
                        PlayerSettings.Android.useCustomKeystore = previousCustomKeystore;
                        PlayerSettings.Android.keystoreName = previousKeystore;
                        PlayerSettings.Android.keystorePass = previousKeystorePass;
                        PlayerSettings.Android.keyaliasName = previousAlias;
                        PlayerSettings.Android.keyaliasPass = previousAliasPass;
                    }
                }
                if (target == BuildTarget.WebGL) PlayerSettings.WebGL.template = previousWebTemplate;
                if (AssetDatabase.IsValidFolder(generatedPath))
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    AssetDatabase.DeleteAsset(generatedPath);
                }
            }
        }

        private static string RequiredSecret(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return !string.IsNullOrEmpty(value) ? value
                : throw new InvalidOperationException($"Set {name} before building staging.");
        }

        private static string Required(string name)
        {
            string value = Environment.GetEnvironmentVariable(name)?.Trim();
            return !string.IsNullOrEmpty(value) ? value
                : throw new InvalidOperationException($"Set {name} before building the pilot.");
        }
    }
}
