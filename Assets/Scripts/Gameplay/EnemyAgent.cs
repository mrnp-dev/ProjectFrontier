using ProjectFrontier.Combat;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// A pooled ruins enemy (#22). All decisions live in <see cref="EnemyBrain"/>; <see cref="FrontierCombatManager"/>
    /// updates every agent from one loop (staggered thinking). Off screen (#39) the visuals stop and the agent holds
    /// still unless it's walking home; enemies only notice the player within their aggro range, which is on screen.
    /// Built inactive with every component added before <see cref="OffscreenCullable"/> is enabled (#56 review note).
    /// </summary>
    public sealed class EnemyAgent : MonoBehaviour, IOffscreenAware
    {
        public readonly EnemyBrain Brain = new EnemyBrain();
        public SpriteRenderer Body;
        public Transform Visual;
        public int Index;
        public int Handle = -1;
        public Vector2 Home;
        public Vector2 Velocity;
        public Vector2 Knock;
        public Vector2 StrikeDir;
        public Vector2 WanderDir;
        public float WanderTimer;
        public float FlashTime;
        public bool StrikeHit;
        public bool OnScreen = true;
        public float Phase;

        public void SetOnScreen(bool onScreen) => OnScreen = onScreen;
    }
}
