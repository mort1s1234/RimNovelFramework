using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public sealed class TypewriterVoiceController
    {
        private readonly string hostObjectName;
        private GameObject audioHost;
        private AudioSource audioSource;

        private float charsPerSecond = 33f;
        private float startRealtime;

        public TypewriterVoiceController(string hostObjectName = "RimNovel_VoicePlayer")
        {
            this.hostObjectName = hostObjectName;
        }

        public bool IsCompleted { get; private set; }

        public bool IsVoicePlaying => audioSource != null && audioSource.clip != null && audioSource.isPlaying;

        public void Begin(string fullText, string voiceClipPath, float charsPerSecond = 33f)
        {
            this.charsPerSecond = Mathf.Max(1f, charsPerSecond);
            startRealtime = Time.realtimeSinceStartup;
            IsCompleted = string.IsNullOrEmpty(fullText);

            Stop();
            if (voiceClipPath.NullOrEmpty()) return;

            EnsureAudioSource();
            AudioClip clip = ContentFinder<AudioClip>.Get(voiceClipPath, false);
            if (clip == null)
            {
                Log.Warning($"[RimNovelFramework] Voice AudioClip not found at path '{voiceClipPath}'.");
                return;
            }

            audioSource.clip = clip;
            audioSource.Play();
        }

        public void Begin(string fullText, AudioClip preloadedClip, float charsPerSecond = 33f)
        {
            this.charsPerSecond = Mathf.Max(1f, charsPerSecond);
            startRealtime = Time.realtimeSinceStartup;
            IsCompleted = string.IsNullOrEmpty(fullText);

            Stop();
            if (preloadedClip == null) return;

            EnsureAudioSource();
            audioSource.clip = preloadedClip;
            audioSource.Play();
        }

        // Returns true on the exact frame typewriter transitions from incomplete to completed
        public bool Update(string fullText)
        {
            if (IsCompleted) return false;

            if (string.IsNullOrEmpty(fullText) || GetVisibleCharCount(fullText) >= fullText.Length)
            {
                IsCompleted = true;
                return true;
            }
            return false;
        }

        public void CompleteNow()
        {
            IsCompleted = true;
        }

        public string GetVisibleText(string fullText)
        {
            if (string.IsNullOrEmpty(fullText)) return string.Empty;
            if (IsCompleted) return fullText;

            int count = GetVisibleCharCount(fullText);
            return count >= fullText.Length ? fullText : fullText.Substring(0, count);
        }

        public void Stop()
        {
            if (audioSource == null) return;
            if (audioSource.isPlaying) audioSource.Stop();
            audioSource.clip = null;
        }

        public void Dispose()
        {
            Stop();
            if (audioHost == null) return;
            Object.Destroy(audioHost);
            audioHost = null;
            audioSource = null;
        }

        private int GetVisibleCharCount(string fullText)
        {
            float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - startRealtime);
            return Mathf.Min(fullText.Length, Mathf.FloorToInt(elapsed * charsPerSecond));
        }

        private void EnsureAudioSource()
        {
            if (audioSource != null) return;
            audioHost = new GameObject(hostObjectName) { hideFlags = HideFlags.HideAndDontSave };
            audioSource = audioHost.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
        }
    }
}
