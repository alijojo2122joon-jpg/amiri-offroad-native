#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEngine;

namespace AmiriOffroad.Native.Editor {
    // Use the generated unityLibrary manifest; preserve Unity's GameActivity and default settings.
    public sealed class NativeUpdateGradle : IPostGenerateGradleAndroidProject {
        public int callbackOrder => 1000;
        public void OnPostGenerateGradleAndroidProject(string path) {
            string src = Path.Combine(path, "src", "main");
            string manifest = Path.Combine(src, "AndroidManifest.xml");
            XNamespace a = "http://schemas.android.com/apk/res/android";
            var doc = XDocument.Load(manifest);
            var root = doc.Root;
            foreach (string permission in new[] { "android.permission.INTERNET", "android.permission.REQUEST_INSTALL_PACKAGES" }) {
                if (!root.Elements("uses-permission").Any(e => (string)e.Attribute(a+"name") == permission))
                    root.AddFirst(new XElement("uses-permission", new XAttribute(a+"name", permission)));
            }
            var app = root.Element("application");
            if (app == null) { app = new XElement("application"); root.Add(app); }
            const string providerName = "com.amiri.offroadupdate.UpdateBridge$Provider";
            if (!app.Elements("provider").Any(p => (string)p.Attribute(a+"name") == providerName)) {
                app.Add(new XElement("provider",
                    new XAttribute(a+"name", providerName),
                    new XAttribute(a+"authorities", "${applicationId}.offroadupdates"),
                    new XAttribute(a+"exported", "false"),
                    new XAttribute(a+"grantUriPermissions", "true"),
                    new XElement("meta-data", new XAttribute(a+"name", "android.support.FILE_PROVIDER_PATHS"),
                        new XAttribute(a+"resource", "@xml/offroad_update_paths"))));
            }
            doc.Save(manifest);
            string xml = Path.Combine(src, "res", "xml");
            Directory.CreateDirectory(xml);
            File.WriteAllText(Path.Combine(xml, "offroad_update_paths.xml"),
                "<paths xmlns:android=\"http://schemas.android.com/apk/res/android\"><cache-path name=\"updates\" path=\"offroad-updates/\"/></paths>");
            string java = Path.Combine(src, "java", "com", "amiri", "offroadupdate");
            Directory.CreateDirectory(java);
            File.Copy("Assets/Editor/UpdateBridge.java.txt", Path.Combine(java, "UpdateBridge.java"), true);
            File.Copy("Assets/Editor/VehicleImportBridge.java.txt", Path.Combine(java,"VehicleImportBridge.java"), true);
            File.Copy("Assets/Editor/PodcastRadioBridge.java.txt", Path.Combine(java,"PodcastRadioBridge.java"), true);
            Debug.Log("Amiri required-update installer added to Android Gradle project.");
        }
    }
}
#endif

