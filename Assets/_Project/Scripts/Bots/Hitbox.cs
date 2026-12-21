using UnityEngine;

namespace AimLock.Bots
{
    public enum HitZone
    {
        Head = 0,
        Chest = 1,
        Stomach = 2,
        Shoulder = 3,
        Legs = 4
    }

    /// <summary>
    /// Attached to each individual zone collider on the humanoid training bot
    /// (Head, Chest, Stomach, Left/Right Shoulder Bait, Legs).
    /// </summary>
    public sealed class Hitbox : MonoBehaviour
    {
        [SerializeField] private HitZone zone = HitZone.Chest;
        [SerializeField] private BotController owner;

        public HitZone Zone => zone;
        public BotController Owner => owner;

        public void Initialize(BotController bot, HitZone hitZone)
        {
            owner = bot;
            zone = hitZone;
        }
    }
}
