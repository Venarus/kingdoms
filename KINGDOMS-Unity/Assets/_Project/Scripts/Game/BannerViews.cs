using System.Collections.Generic;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Banners of a match: who holds a place, who is taking it, and the ground that counts.</summary>
    public sealed class BannerViews : MonoBehaviour
    {
        private readonly List<GameObject> poles = new List<GameObject>();
        private readonly List<int> owners = new List<int>();
        private MaterialPropertyBlock block;
        private readonly List<Mesh> rings = new List<Mesh>();

        private void Start()
        {
            block = new MaterialPropertyBlock();
            GameSession.Instance.WorldChanged += Clear;
        }

        private void OnDestroy()
        {
            if (GameSession.Instance != null) GameSession.Instance.WorldChanged -= Clear;
        }

        private void Clear()
        {
            foreach (GameObject pole in poles) Destroy(pole);
            foreach (Mesh ring in rings) Destroy(ring);
            poles.Clear();
            rings.Clear();
            owners.Clear();
        }

        private void LateUpdate()
        {
            GameSession session = GameSession.Instance;
            MatchState match = session.Match;
            if (match == null) return;
            for (int i = 0; i < match.Banners.Count; i += 1)
            {
                Banner banner = match.Banners[i];
                Vector3 place = session.OnGround(banner.Place.X, banner.Place.Z);
                // The flag of the crossing stands on the parapet, not in the way.
                if (banner.Kind == BannerKind.Crossing) place += new Vector3(0, 0, -3.2f);
                if (poles.Count <= i)
                {
                    poles.Add(Instantiate(session.Library.Prefab("SM_Banner_A"), place, Quaternion.Euler(0, 20, 0), transform));
                    owners.Add(int.MinValue);
                    rings.Add(PowerViews.GroundRing(session, session.OnGround(banner.Place.X, banner.Place.Z), (float)Banner.Radius, 0.3f));
                }
                if (owners[i] != banner.OwnerId)
                {
                    owners[i] = banner.OwnerId;
                    CompanyViews.Dye(poles[i], Heraldry.Of(banner.OwnerId), block);
                    if (Time.timeSinceLevelLoad > 5 && banner.OwnerId >= 0) Effects.Instance?.Point(place, Heraldry.Of(banner.OwnerId), 12);
                }
                float share = (float)banner.Progress / Banner.HoursToTake;
                // While somebody takes the place, the cloth comes down and the ring takes the new colour.
                poles[i].transform.position = place + Vector3.down * (share * 2.6f);
                Color color = Color.Lerp(Heraldry.Of(banner.OwnerId), Heraldry.Of(banner.ClaimantId), banner.ClaimantId >= 0 ? 0.35f + 0.65f * Mathf.PingPong(Time.time * 1.6f, 1) : 0);
                color.a = 0.5f;
                block.Clear();
                block.SetColor("_BaseColor", color);
                Graphics.RenderMesh(new RenderParams(session.Library.ghost) { matProps = block }, rings[i], 0, Matrix4x4.identity);
            }
        }
    }
}
