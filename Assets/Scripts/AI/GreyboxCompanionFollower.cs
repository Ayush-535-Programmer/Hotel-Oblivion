using HotelOblivion.Player;
using UnityEngine;
using UnityEngine.AI;

namespace HotelOblivion.AI
{
    /// <summary>
    /// Lightweight NavMesh companion follower for greybox Rek and Ryan placeholders.
    /// Validates stairs, doorways, and NavMesh navigation in Phase 2 while supporting scripted override targets.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class GreyboxCompanionFollower : MonoBehaviour
    {
        [Header("Target & Spacing")]
        [Tooltip("Player transform to follow. Auto-resolved from PlayerMotor if left empty.")]
        [SerializeField] private Transform playerTarget;

        [Tooltip("Local offset relative to the player so companions stand apart cleanly in narrow doorways.")]
        [SerializeField] private Vector3 followOffset = new Vector3(0.8f, 0f, -1.2f);

        [Header("Agent Tuning")]
        [SerializeField, Min(0.5f)] private float stoppingDistance = 2.0f;
        [SerializeField, Min(0.5f)] private float moveSpeed = 3.5f;
        [SerializeField, Min(60f)] private float angularSpeed = 360f;
        [SerializeField, Min(0.1f)] private float agentRadius = 0.28f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.15f;

        private NavMeshAgent _agent;
        private Transform _overrideTarget;
        private float _repathTimer;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            ConfigureAgent();
            ResolvePlayerTarget();
        }

        private void OnEnable()
        {
            ConfigureAgent();
            ResolvePlayerTarget();
            _repathTimer = 0f;
        }

        private void Update()
        {
            if (_agent == null || !_agent.isOnNavMesh)
            {
                return;
            }

            _repathTimer -= Time.deltaTime;
            if (_repathTimer > 0f)
            {
                return;
            }

            _repathTimer = repathInterval;

            if (_overrideTarget != null)
            {
                _agent.stoppingDistance = 0.35f;
                _agent.SetDestination(_overrideTarget.position);
                return;
            }

            if (playerTarget == null)
            {
                ResolvePlayerTarget();
                if (playerTarget == null)
                {
                    return;
                }
            }

            _agent.stoppingDistance = stoppingDistance;
            Vector3 desiredPosition = playerTarget.TransformPoint(followOffset);
            if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
            else
            {
                _agent.SetDestination(playerTarget.position);
            }
        }

        /// <summary>
        /// Directs this companion to move to and hold at a scripted target transform.
        /// </summary>
        public void SetOverrideTarget(Transform target)
        {
            _overrideTarget = target;
            _repathTimer = 0f;
            if (_agent != null && _agent.isOnNavMesh && target != null)
            {
                _agent.stoppingDistance = 0.35f;
                _agent.SetDestination(target.position);
            }
        }

        /// <summary>
        /// Clears any scripted override target and resumes following the player.
        /// </summary>
        public void ClearOverrideTarget()
        {
            _overrideTarget = null;
            _repathTimer = 0f;
            if (_agent != null)
            {
                _agent.stoppingDistance = stoppingDistance;
            }
        }

        /// <summary>
        /// Safely warps the companion onto the given position using <see cref="NavMeshAgent.Warp"/>.
        /// </summary>
        public void WarpTo(Vector3 pos)
        {
            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            Vector3 targetPos = pos;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
            {
                targetPos = hit.position;
            }

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.Warp(targetPos);
                _agent.ResetPath();
            }
            else
            {
                transform.position = targetPos;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.Warp(targetPos);
                }
            }
        }

        private void ConfigureAgent()
        {
            if (_agent == null)
            {
                return;
            }

            _agent.stoppingDistance = stoppingDistance;
            _agent.speed = moveSpeed;
            _agent.angularSpeed = angularSpeed;
            _agent.radius = agentRadius;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        }

        private void ResolvePlayerTarget()
        {
            if (playerTarget != null)
            {
                return;
            }

            PlayerMotor motor = FindFirstObjectByType<PlayerMotor>();
            if (motor != null)
            {
                playerTarget = motor.transform;
            }
        }
    }
}
