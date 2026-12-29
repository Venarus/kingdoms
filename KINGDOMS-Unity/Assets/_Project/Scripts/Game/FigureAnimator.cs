using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Plays the clips of a workshop figure by name with short blends.</summary>
    public sealed class FigureAnimator : MonoBehaviour
    {
        [SerializeField] private Animation[] players = new Animation[0];

        private string current;
        private float pace;

        public string Current => current;

        public void Configure(Animation[] animations)
        {
            players = animations;
        }

        /// <summary>Seconds of a clip at normal speed.</summary>
        public float Length(string clip) => players.Length > 0 && players[0][clip] != null ? players[0][clip].length : 1;

        public bool Has(string clip) => players.Length > 0 && players[0].GetClip(clip) != null;

        public void Play(string clip, float speed = 1, bool restart = false)
        {
            if (current == clip && !restart && Mathf.Abs(speed - pace) < 0.02f) return;
            pace = speed;
            foreach (Animation player in players)
            {
                AnimationState state = player[clip];
                if (state == null) continue;
                state.speed = speed;
                if (current == clip && !restart) continue;
                // Every figure starts at its own moment, so crowds do not march like one man.
                if (state.wrapMode == WrapMode.Loop && !restart) state.time = Mathf.Repeat(GetInstanceID() * 0.137f, state.length);
                else state.time = 0;
                player.CrossFade(clip, restart ? 0.08f : 0.18f);
            }
            current = clip;
        }
    }
}
