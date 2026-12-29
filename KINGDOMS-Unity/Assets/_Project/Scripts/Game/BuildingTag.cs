using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Connects a building model with its simulation id.</summary>
    public sealed class BuildingTag : MonoBehaviour
    {
        public int Id { get; set; } = -1;

        public int OwnerId { get; set; } = -1;
    }
}
