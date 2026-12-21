using System;
using AimLock.Bots;
using UnityEngine;

namespace AimLock.Scenarios
{
    /// <summary>
    /// Reusable corner/cover anchor (powers M3 Tactical Peek Arena and M5 Mirage A / Ascent A bomb sites).
    /// Defines hidden position behind cover, exact wall corner edge, and peek travel direction.
    /// </summary>
    [Serializable]
    public sealed class AngleNodeData
    {
        public string Id;
        public Vector3 HiddenPos;
        public Vector3 WallEdgePos;
        public Vector3 PeekDir;
        public PeekType[] AllowedPeeks;
    }
}
