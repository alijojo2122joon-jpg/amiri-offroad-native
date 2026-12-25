using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AmiriOffroad.Native.Editor {
    // Laptop-only candidate: never replaces the signed public test release.
    public static class LocalPlaytestBuild {
        const string LocalId = "com.amiri.offroadnative.localtest";
        const string Output = "Builds/AmiriOffroad-LocalTest-v23.apk";

        [MenuItem("Amiri Offroad/3. Build independent local test APK")]
        public static void Build() {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Install Android Build Support, Android SDK & NDK Tools and OpenJDK through Unity Hub.");
            // Generate the same canonical scene/material setup as cloud builds.
            NativeSetup.Prepare();
            var target = NamedBuildTarget.Android;
            string oldId = PlayerSettings.GetApplicationIdentifier(target);
            string oldName = PlayerSettings.productName, oldVersion = PlayerSettings.bundleVersion;
            int oldCode = PlayerSettings.Android.bundleVersionCode;
            bool oldSigning = PlayerSettings.Android.useCustomKeystore;
            bool oldBundle = EditorUserBuildSettings.buildAppBundle;
            try {
                PlayerSettings.SetApplicationIdentifier(target, LocalId);
                PlayerSettings.productName = "Amiri Offroad Local Test";
                PlayerSettings.bundleVersion = "0.23-local-test";
                PlayerSettings.Android.bundleVersionCode = 23;
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory("Builds");
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) throw new InvalidOperationException("No prepared scene.");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = scenes, locationPathName = Output,
                    target = BuildTarget.Android, options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Local test build failed: " + report.summary.result);
                Debug.Log("Independent APK ready: " + Path.GetFullPath(Output));
            } finally {
                PlayerSettings.SetApplicationIdentifier(target, oldId);
                PlayerSettings.productName = oldName;
                PlayerSettings.bundleVersion = oldVersion;
                PlayerSettings.Android.bundleVersionCode = oldCode;
                PlayerSettings.Android.useCustomKeystore = oldSigning;
                EditorUserBuildSettings.buildAppBundle = oldBundle;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
