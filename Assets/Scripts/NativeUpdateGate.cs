using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

namespace AmiriOffroad.Native {
    // Pre-release distribution only. The store edition must use its store update flow.
    public sealed class NativeUpdateGate : MonoBehaviour {
        const string Feed = "https://raw.githubusercontent.com/alijojo2122joon-jpg/amiri-offroad-native/main/updates/android.json";
        const string Package = "com.amiri.offroadnative";
        const string CacheKey = "amiri.native.required_update.v1";
        const string ReleasePath = "/alijojo2122joon-jpg/amiri-offroad-native/releases/download/";
        const string RawPath = "/alijojo2122joon-jpg/amiri-offroad-native/main/updates/packages/";
        const long MaxBytes = 500L * 1024 * 1024;
        [Serializable] public sealed class Release {
            public bool enabled;
            public string packageId, versionName, sha256, downloadUrl, notes;
            public int versionCode;
            public long sizeBytes;
        }
        public static bool IsBlocked { get; private set; }
        Action launch;
        Camera gateCamera;
        VideoPlayer backgroundVideo;
        VideoClip backgroundClip;
        Release required;
        int installed;
        bool started, checking, downloading, verifying, launched;
        float nextCheck, previousTimeScale = 1, progress;
        string message = "", verifiedFile;
        GUIStyle headline, body, button;
        
        public static void CheckThenLaunch(Action start) {
#if UNITY_ANDROID && !UNITY_EDITOR
            // Independent developer APK only; the public package keeps its mandatory update gate.
            if (Application.identifier == "com.amiri.offroadnative.localtest") { start(); return; }
            var gate = new GameObject("Required update gate").AddComponent<NativeUpdateGate>();
            gate.launch = start;
            DontDestroyOnLoad(gate.gameObject);
            gate.Begin();
#else
            start();
#endif
        }
        void Begin() {
            started = true; installed = InstalledCode();
            if (installed <= 0) { Debug.LogWarning("Cannot read installed package version; starting offline."); ContinueGame(); return; }
            if (TryParse(PlayerPrefs.GetString(CacheKey, ""), out var remembered) && remembered.enabled && remembered.versionCode > installed)
                required = remembered;
            else { PlayerPrefs.DeleteKey(CacheKey); PlayerPrefs.Save(); }
            Block();
            StartCoroutine(Check(true));
        }
        int InstalledCode() {
#if UNITY_ANDROID && !UNITY_EDITOR
            try {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var manager = activity.Call<AndroidJavaObject>("getPackageManager");
                using var info = manager.Call<AndroidJavaObject>("getPackageInfo", activity.Call<string>("getPackageName"), 0);
                return info.Get<int>("versionCode");
            } catch (Exception e) { Debug.LogWarning(e.Message); }
#endif
            return -1;
        }
        static bool TryParse(string json, out Release info) {
            info = null;
            if (string.IsNullOrEmpty(json) || json.Length > 16000) return false;
            try { info = JsonUtility.FromJson<Release>(json); } catch { return false; }
            if (info == null || info.packageId != Package) return false;
            if (!info.enabled) return info.versionCode == 0;
            if (info.versionCode <= 0 || info.sizeBytes <= 0 || info.sizeBytes > MaxBytes ||
                string.IsNullOrEmpty(info.sha256) || info.sha256.Length != 64) return false;
            foreach (char c in info.sha256) if (!Uri.IsHexDigit(c)) return false;
            if (!Uri.TryCreate(info.downloadUrl, UriKind.Absolute, out var u) || u.Scheme != "https" ||
                !u.IsDefaultPort || !string.IsNullOrEmpty(u.UserInfo) || !string.IsNullOrEmpty(u.Fragment)) return false;
            bool allowed = (u.Host == "github.com" && u.AbsolutePath.StartsWith(ReleasePath, StringComparison.Ordinal)) ||
                (u.Host == "raw.githubusercontent.com" && u.AbsolutePath.StartsWith(RawPath, StringComparison.Ordinal));
            return allowed && u.AbsolutePath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase);
        }
        void Block() {
            if (!IsBlocked) { previousTimeScale = Time.timeScale; Time.timeScale = 0; IsBlocked = true; }
            if (!launched && !gateCamera) {
                gateCamera = new GameObject("Update background").AddComponent<Camera>();
                gateCamera.clearFlags = CameraClearFlags.SolidColor;
                gateCamera.backgroundColor = new Color(.035f,.055f,.085f);
                gateCamera.cullingMask = 0;
            }
            if (required != null) StartBackground();
        }
        void StartBackground() {
            if (backgroundVideo) return;
            backgroundClip = Resources.Load<VideoClip>("Update/update-background");
            if (!backgroundClip) return;
            backgroundVideo = gameObject.AddComponent<VideoPlayer>();
            backgroundVideo.playOnAwake = false; backgroundVideo.source = VideoSource.VideoClip;
            backgroundVideo.clip = backgroundClip; backgroundVideo.isLooping = true;
            backgroundVideo.renderMode = VideoRenderMode.APIOnly;
            backgroundVideo.audioOutputMode = VideoAudioOutputMode.Direct;
            if(backgroundClip.audioTrackCount>0){
                backgroundVideo.controlledAudioTrackCount=1;
                backgroundVideo.EnableAudioTrack(0,true);
                backgroundVideo.prepareCompleted += vp => {if(vp.audioTrackCount>0){vp.SetDirectAudioMute(0,false);if(vp.canSetDirectAudioVolume)vp.SetDirectAudioVolume(0,1f);}};
            }
            backgroundVideo.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            backgroundVideo.skipOnDrop = true;
            backgroundVideo.errorReceived += (vp, error) => Debug.LogWarning("Update background: " + error);
            backgroundVideo.Play();
        }
        void StopBackground() {
            if (backgroundVideo) { backgroundVideo.Stop(); backgroundVideo.clip = null; Destroy(backgroundVideo); backgroundVideo = null; }
            if (backgroundClip) { Resources.UnloadAsset(backgroundClip); backgroundClip = null; }
        }
        void ContinueGame() {
            StopBackground();
            if (IsBlocked) { IsBlocked = false; Time.timeScale = previousTimeScale; }
            if (gateCamera) { gateCamera.enabled = false; Destroy(gateCamera.gameObject); }
            if (!launched) { launched = true; launch?.Invoke(); }
        }
        IEnumerator Check(bool initial) {
            if (checking || downloading || verifying) yield break;
            checking = true; nextCheck = Time.realtimeSinceStartup + 300f;
            if (initial || required != null) message = "Checking for the latest version...";
            bool valid = false; Release latest = null;
            using (var request = UnityWebRequest.Get(Feed + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds())) {
                request.timeout = 8; request.redirectLimit = 3;
                var op = request.SendWebRequest();
                float end = Time.realtimeSinceStartup + 9f;
                while (!op.isDone && Time.realtimeSinceStartup < end) yield return null;
                if (!op.isDone) request.Abort();
                if (request.result == UnityWebRequest.Result.Success)
                    valid = TryParse(request.downloadHandler.text, out latest);
            }
            checking = false;
            if (valid) {
                if (latest.enabled && latest.versionCode > installed) {
                    if (required == null || required.versionCode != latest.versionCode ||
                        !string.Equals(required.sha256, latest.sha256, StringComparison.OrdinalIgnoreCase)) verifiedFile = null;
                    required = latest;
                    PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(required)); PlayerPrefs.Save();
                } else {
                    required = null; verifiedFile = null; PlayerPrefs.DeleteKey(CacheKey); PlayerPrefs.Save();
                }
            }
            if (required != null) {
                Block();
                message = valid ? "Install the newest version to continue." :
                    "A required update is pending. Reconnect to download it.";
            } else ContinueGame(); // No confirmed newer version: offline play remains available.
        }
        void Update() {
            if (started && installed > 0 && !checking && !downloading && !verifying &&
                Time.realtimeSinceStartup >= nextCheck) StartCoroutine(Check(false));
        }
        void OnApplicationFocus(bool focused) {
            if (focused && started && installed > 0 && !checking && !downloading && !verifying &&
                Time.realtimeSinceStartup >= nextCheck - 270f) StartCoroutine(Check(false));
        }
        string UpdateDirectory() {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var dir = activity.Call<AndroidJavaObject>("getCacheDir");
            return Path.Combine(dir.Call<string>("getAbsolutePath"), "offroad-updates");
#else
            return Path.Combine(Application.temporaryCachePath, "offroad-updates");
#endif
        }
        static string Hash(string path) {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }
        static void Remove(string path) { try { if (File.Exists(path)) File.Delete(path); } catch {} }
        IEnumerator Download() {
            if (required == null || downloading || verifying || checking) yield break;
            var expected = required; string temp = null, final = null;
            downloading = true; progress = 0; message = "Preparing download...";
            try {
                var directory = UpdateDirectory(); Directory.CreateDirectory(directory);
                final = Path.Combine(directory, "update-" + expected.versionCode + ".apk");
                temp = final + ".part"; Remove(temp); Remove(final);
            } catch (Exception e) { message = "Cannot save update: " + e.Message; downloading = false; }
            if (!downloading) yield break;
            bool ok;
            using (var request = UnityWebRequest.Get(expected.downloadUrl)) {
                request.downloadHandler.Dispose();
                request.downloadHandler = new DownloadHandlerFile(temp) { removeFileOnAbort = true };
                request.timeout = 1200; request.redirectLimit = 6;
                var op = request.SendWebRequest();
                while (!op.isDone) {
                    if (request.downloadedBytes > (ulong)expected.sizeBytes) { request.Abort(); break; }
                    progress = Mathf.Clamp01((float)request.downloadedBytes / expected.sizeBytes);
                    message = "Downloading update... " + Mathf.RoundToInt(progress * 100f) + "%";
                    yield return null;
                }
                ok = request.result == UnityWebRequest.Result.Success;
            }
            downloading = false;
            if (!ok) { Remove(temp); message = "Download interrupted. Try again."; yield break; }
            verifying = true; message = "Verifying update...";
            var task = Task.Run(() => new FileInfo(temp).Length == expected.sizeBytes &&
                string.Equals(Hash(temp), expected.sha256, StringComparison.OrdinalIgnoreCase));
            while (!task.IsCompleted) yield return null;
            verifying = false;
            if (task.IsFaulted || task.IsCanceled || !task.Result) {
                Remove(temp); message = "The file did not pass verification. Try downloading again."; yield break;
            }
            try { File.Move(temp, final); verifiedFile = final; message = "Update downloaded and verified."; }
            catch { Remove(temp); message = "Could not save verified update. Try again."; verifiedFile = null; }
            if (verifiedFile != null) OfferInstaller();
        }
        void OfferInstaller() {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (required == null || string.IsNullOrEmpty(verifiedFile) || !File.Exists(verifiedFile)) {
                verifiedFile = null; message = "Download the update first."; return;
            }
            try {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.amiri.offroadupdate.UpdateBridge");
                message = bridge.CallStatic<string>("install", activity, verifiedFile, required.versionCode);
            } catch (Exception e) { message = "Unable to open Android installer: " + e.Message; }
#endif
        }
        void OnGUI() {
            if (!IsBlocked) return;
            float w = Screen.width, h = Screen.height; float s = Mathf.Min(w,h);
            var prior = GUI.color; GUI.depth = -1000;
            GUI.color = new Color(.035f,.055f,.085f,1); GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);
            if (backgroundVideo && backgroundVideo.isPrepared && backgroundVideo.texture) {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0,0,w,h), backgroundVideo.texture, ScaleMode.ScaleAndCrop, false);
                GUI.color = new Color(.015f,.025f,.045f,.62f);
                GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);
            }
            GUI.color = prior;
            if (headline == null) {
                headline = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
                body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                button = new GUIStyle(GUI.skin.button);
            }
            headline.fontSize = Mathf.Clamp(Mathf.RoundToInt(s*.065f),22,64);
            body.fontSize = Mathf.Clamp(Mathf.RoundToInt(s*.037f),14,36); button.fontSize = body.fontSize;
            headline.normal.textColor = Color.white; body.normal.textColor = new Color(.85f,.9f,.95f);
            GUI.Label(new Rect(w*.12f,h*.12f,w*.76f,h*.15f), required == null ? "AMIRI OFFROAD" : "UPDATE REQUIRED", headline);
            string details = required == null ? message : "Version " + required.versionName + "  |  " +
                (required.sizeBytes / 1048576f).ToString("0.0") + " MB\n" + message;
            GUI.Label(new Rect(w*.12f,h*.30f,w*.76f,h*.24f),details,body);
            if (downloading) {
                GUI.Box(new Rect(w*.2f,h*.58f,w*.6f,h*.035f),"");
                GUI.color = new Color(.23f,.69f,.48f);GUI.DrawTexture(new Rect(w*.2f,h*.58f,w*.6f*progress,h*.035f),Texture2D.whiteTexture);
                GUI.color = prior;
            }
            if (!checking && !downloading && !verifying && required != null) {
                if (GUI.Button(new Rect(w*.24f,h*.65f,w*.52f,h*.14f), string.IsNullOrEmpty(verifiedFile) ? "DOWNLOAD UPDATE" : "INSTALL UPDATE")) {
                    if (string.IsNullOrEmpty(verifiedFile)) StartCoroutine(Download()); else OfferInstaller();
                }
                if (GUI.Button(new Rect(w*.34f,h*.83f,w*.32f,h*.10f),"CHECK AGAIN")) StartCoroutine(Check(false));
            }
        }
    }
}
