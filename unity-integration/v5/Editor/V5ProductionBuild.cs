using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DragonArena.EditorTools
{
    // Import ONLY into the verified private disposable V5 release workspace.
    // Builds a candidate, never grants release approval or publishes to Play.
    // Signing inputs are process environment only; do not commit or log them.
    public static class V5ProductionBuild
    {
        private static string Required(string key)
        {
            string value=Environment.GetEnvironmentVariable(key);
            if(string.IsNullOrWhiteSpace(value))throw new InvalidOperationException("Missing required "+key);
            return value;
        }
        private static void Require(bool ok,string reason)
        {if(!ok)throw new InvalidOperationException(reason);}
        private static readonly string[] Scenes={"Init","Menu","Game","Skins"};
        // Read-only release preflight: no identity changes, signing inputs or artifacts.
        public static void ValidateNativeSource()
        {
            Require(Application.unityVersion=="6000.6.10f1","Verified Unity 6 editor required.");
            Require(EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android,"Android build target required.");
            Require(!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Editor must be ready.");
            Require(!EditorUserBuildSettings.development&&!EditorUserBuildSettings.allowDebugging,
                "Development/debug build flags forbidden.");
            var defines=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Select(s=>s.Trim());
            Require(!defines.Contains("DRAGON_ARENA_QA_FIXTURE"),"Remove the QA fixture define before a release build.");
            Require((int)PlayerSettings.Android.minSdkVersion==26&&(int)PlayerSettings.Android.targetSdkVersion==36,
                "Explicit min26/target36 required.");
            Require(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)==ScriptingImplementation.IL2CPP,
                "IL2CPP required.");
            var abi=PlayerSettings.Android.targetArchitectures;
            Require((abi&AndroidArchitecture.ARM64)!=0&&(abi&AndroidArchitecture.ARMv7)!=0,
                "Preserve ARM64 and ARMv7.");
            var actual=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            Require(actual.SequenceEqual(Scenes.Select(s=>"Assets/SnakeWarzIO/_Scenes/"+s+".unity"))&&actual.All(File.Exists),
                "Verified scene order required.");
            // The recovered QA validator checks actual private scene and prefab references.
            var validate=typeof(PreviewBuild).GetMethod("ValidateQA",BindingFlags.Public|BindingFlags.Static,
                null,Type.EmptyTypes,null);
            Require(validate!=null,"Verified private PreviewBuild.ValidateQA missing.");
            validate.Invoke(null,null);
            Debug.Log("V5_NATIVE_RELEASE_PREFLIGHT_PASS (source and configuration only; no signing).");
        }
        // Local packaging proof only. Deliberately uses the non-production app ID
        // and default QA signer; the result must never be submitted to Play.
        public static void BuildQaPackagingProbe()
        {
            ValidateNativeSource();
            Require(PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)=="io.dragonarena.unityqa"&&
                !PlayerSettings.Android.useCustomKeystore,"QA probe requires the QA application ID and no custom signer.");
            string output=Required("DRAGON_ARENA_V5_QA_BUNDLE");
            Require(Path.IsPathRooted(output)&&Path.GetFileName(output).EndsWith("-NOT-FOR-PLAY.aab",StringComparison.OrdinalIgnoreCase)&&
                !File.Exists(output)&&Directory.Exists(Path.GetDirectoryName(output)),"Fresh absolute -NOT-FOR-PLAY.aab path required.");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            bool oldBundle=EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle=true;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=scenes,locationPathName=output,target=BuildTarget.Android,options=BuildOptions.None
                });
                Require(report.summary.result==BuildResult.Succeeded&&File.Exists(output)&&new FileInfo(output).Length>0,
                    "QA bundle packaging failed.");
                Debug.Log("V5_QA_AAB_PROBE_PASS (not eligible for Play upload).");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle=oldBundle;
            }
        }

        public static void Build()
        {
            Require(Required("DRAGON_ARENA_V5_BUILD_AUTHORIZED")=="YES","Explicit local build authorization required.");
            ValidateNativeSource();
            string output=Required("DRAGON_ARENA_V5_AAB");
            Require(Path.IsPathRooted(output)&&output.EndsWith(".aab",StringComparison.OrdinalIgnoreCase)&&
                !File.Exists(output)&&Directory.Exists(Path.GetDirectoryName(output)),"Fresh absolute AAB output required.");
            string package=Required("DRAGON_ARENA_V5_PACKAGE");
            Require(Regex.IsMatch(package,@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$")&&
                !new[]{".unityqa",".preview",".debug",".test"}.Any(s=>package.EndsWith(s,StringComparison.Ordinal)),
                "Approved production package required.");
            string version=Required("DRAGON_ARENA_V5_VERSION");
            Require(int.TryParse(Required("DRAGON_ARENA_V5_CODE"),out int code)&&code>16&&code<=2100000000,
                "Version code must exceed R4.");
            Require(int.TryParse(Required("DRAGON_ARENA_V5_HIGHEST_CONSOLE_CODE"),out int highest)&&highest>=0&&code>highest,
                "Owner-confirmed highest Console code required.");
            string keyStore=Required("DRAGON_ARENA_KEYSTORE");
            Require(Path.IsPathRooted(keyStore)&&File.Exists(keyStore),"Existing approved keystore required.");
            string alias=Required("DRAGON_ARENA_KEY_ALIAS");
            string storePass=Required("DRAGON_ARENA_KEYSTORE_PASS");
            string keyPass=Required("DRAGON_ARENA_KEY_PASS");

            Require(PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)==package&&
                PlayerSettings.bundleVersion==version&&PlayerSettings.Android.bundleVersionCode==code,
                "Preconfigured production identity mismatch.");
            var actual=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();

            bool oldBundle=EditorUserBuildSettings.buildAppBundle,oldCustom=PlayerSettings.Android.useCustomKeystore;
            string oldStore=PlayerSettings.Android.keystoreName,oldAlias=PlayerSettings.Android.keyaliasName;
            try
            {
                EditorUserBuildSettings.buildAppBundle=true;
                PlayerSettings.Android.useCustomKeystore=true;
                PlayerSettings.Android.keystoreName=keyStore;
                PlayerSettings.Android.keyaliasName=alias;
                PlayerSettings.Android.keystorePass=storePass;
                PlayerSettings.Android.keyaliasPass=keyPass;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=actual,locationPathName=output,target=BuildTarget.Android,options=BuildOptions.None
                });
                Require(report.summary.result==BuildResult.Succeeded&&File.Exists(output)&&new FileInfo(output).Length>0,
                    "Candidate AAB build failed; do not submit partial output.");
                Debug.Log("V5 CANDIDATE AAB BUILT — independent verification and release hold remain.");
            }
            finally
            {
                PlayerSettings.Android.keystorePass=string.Empty;
                PlayerSettings.Android.keyaliasPass=string.Empty;
                PlayerSettings.Android.keyaliasName=oldAlias;
                PlayerSettings.Android.keystoreName=oldStore;
                PlayerSettings.Android.useCustomKeystore=oldCustom;
                EditorUserBuildSettings.buildAppBundle=oldBundle;
            }
        }
    }
}
