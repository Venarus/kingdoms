using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Plays the clips of a workshop figure by name with short blends.</summary>
    public sealed class FigureAnimator : MonoBehaviour
    {
        [SerializeField] private Animation[] players = new Animation[0];

        private string current;

        public string Current => current;

        public void Configure(Animation[] animations)
        {
            players = animations;
        }

        public bool Has(string clip) => players.Length > 0 && players[0].GetClip(clip) != null;

        public void Play(string clip, float speed = 1, bool restart = false)
        {
            foreach (Animation player in players)
            {
                AnimationState state = player[clip];
                if (state == null) continue;
                state.speed = speed;
                if (current == clip && !restart) continue;
                // Every figure starts at its own moment, so crowds do not march like one man.
                if (state.wrapMode == WrapMode.Loop) state.time = Mathf.Repeat(GetInstanceID() * 0.137f, state.length);
                else state.time = 0;
                player.CrossFade(clip, 0.18f);
            }
            current = clip;
        }
    }
}
