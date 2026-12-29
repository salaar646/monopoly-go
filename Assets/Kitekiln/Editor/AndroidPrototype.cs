using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Kitekiln.Editor
{
    public static class AndroidPrototype
    {
        [MenuItem("Kitekiln/Build development APK")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active build profile to Android first.");
            Directory.CreateDirectory("Builds");
            bool wasBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Sunbell.unity" },
                    target = BuildTarget.Android,
                    locationPathName = "Builds/Kitekiln.apk",
                    options = BuildOptions.Development
                });
                if (result.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Android build failed. Inspect the Unity log.");
            }
            finally { EditorUserBuildSettings.buildAppBundle = wasBundle; }
        }
    }
}
