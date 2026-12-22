#nullable enable
using UnityEngine;
using UnityEngine.Audio;

namespace Strand.Modules.Audio
{
    /// <summary>
    /// Sends each Strand audio channel to a group of an Audio Mixer, for effects such as reverb, ducking
    /// or snapshots. Put one in the first scene; the routing stays for the rest of the game.
    /// </summary>
    [AddComponentMenu("Strand/Audio Mixer Routing")]
    public sealed class StrandAudioMixer : MonoBehaviour
    {
        [Tooltip("Sound effects.")] public AudioMixerGroup? sfx;
        [Tooltip("Looping ambient sounds.")] public AudioMixerGroup? ambient;
        [Tooltip("Voice lines.")] public AudioMixerGroup? voice;
        public AudioMixerGroup? music;
        [Tooltip("Menu and button sounds.")] public AudioMixerGroup? ui;

        void Awake() => Route();

        void OnValidate()
        {
            if (Application.isPlaying) Route();
        }

        public void Route()
        {
            StrandAudio.SetGroup("sfx", sfx);
            StrandAudio.SetGroup("ambient", ambient);
            StrandAudio.SetGroup("voice", voice);
            StrandAudio.SetGroup("music", music);
            StrandAudio.SetGroup("ui", ui);
        }
    }
}
