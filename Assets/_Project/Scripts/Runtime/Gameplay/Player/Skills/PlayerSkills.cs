using System;
using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Player;
using WhereAreU.Gameplay.Combat;

namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Equips up to two <see cref="PlayerSkillDefinition"/> assets, pre-creates their runners and
    /// throwing-knife pool (3) in <see cref="Awake"/>, hooks into <see cref="PlayerActions"/>, and
    /// registers <see cref="IPlayerSkillReadout"/> with <see cref="Services"/> for the HUD.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerActions))]
    public sealed class PlayerSkills : MonoBehaviour, IPlayerSkillReadout, PlayerActions.ISkillHooks
    {
        private const int KnifePoolSize = 3;
        private const int ThrowingKnifeSlot = 1;
        private const string LevelScenePrefix = "Level_";

        [Header("Equipped Skills")]
        [Tooltip("Two equipped skill definitions (slot 0 = Skill 1, slot 1 = Skill 2).")]
        [SerializeField] private PlayerSkillDefinition[] _slots = new PlayerSkillDefinition[PlayerActionLogic.MaxSkillSlots];

        [Header("Projectile Pool")]
        [Tooltip("Prefab for the pooled throwing knives (3 created at scene root in Awake).")]
        [SerializeField] private ThrownKnife _thrownKnifePrefab;

        private PlayerActions _actions;
        private ISkillRunner[] _runners = Array.Empty<ISkillRunner>();
        private ThrownKnife[] _knifePool = Array.Empty<ThrownKnife>();
        private readonly bool[] _slotUnlocked = new bool[PlayerActionLogic.MaxSkillSlots];
        private bool _registeredReadout;

        /// <inheritdoc />
        public int SlotCount => _slots != null ? _slots.Length : 0;

        /// <summary>
        /// Prefab assigned for pooled throwing knives.
        /// </summary>
        public ThrownKnife ThrownKnifePrefab => _thrownKnifePrefab;

        /// <summary>
        /// Live pooled knife instances (allocated once in Awake).
        /// </summary>
        public ThrownKnife[] KnifePool => _knifePool;

        /// <summary>
        /// Returns the skill definition assigned to <paramref name="slot"/>, or null if out of range.
        /// </summary>
        public PlayerSkillDefinition GetSlotDefinition(int slot)
        {
            if (_slots == null || slot < 0 || slot >= _slots.Length)
            {
                return null;
            }

            return _slots[slot];
        }

        /// <inheritdoc />
        public string GetSlotName(int slot)
        {
            var def = GetSlotDefinition(slot);
            return def != null ? def.DisplayName : string.Empty;
        }

        /// <inheritdoc />
        public float GetCooldown01(int slot)
        {
            return _actions != null ? _actions.GetSkillCooldown01(slot) : 0f;
        }

        /// <inheritdoc />
        public bool IsSlotUnlocked(int slot)
        {
            return slot >= 0 && slot < _slotUnlocked.Length && _slotUnlocked[slot] && GetSlotDefinition(slot) != null;
        }

        /// <summary>
        /// Locks or unlocks <paramref name="slot"/> for both combat input and HUD visibility.
        /// </summary>
        public void SetSlotUnlocked(int slot, bool unlocked)
        {
            if (slot < 0 || slot >= _slotUnlocked.Length)
            {
                return;
            }

            _slotUnlocked[slot] = unlocked;
            if (_actions != null)
            {
                _actions.SetSkillLocked(slot, !unlocked);
            }
        }

        private void Awake()
        {
            _actions = GetComponent<PlayerActions>();
            var motor = GetComponent<PlayerMotor2D>();
            TryGetComponent<PlayerFx>(out var fx);

            // Fill knife pool at scene root (never as children of the player).
            if (_thrownKnifePrefab != null)
            {
                _knifePool = new ThrownKnife[KnifePoolSize];
                for (var i = 0; i < KnifePoolSize; i++)
                {
                    var knife = Instantiate(_thrownKnifePrefab);
                    knife.gameObject.SetActive(false);
                    _knifePool[i] = knife;
                }
            }

            var context = new SkillContext(transform, motor, _actions, fx, _knifePool);
            var count = _slots != null ? _slots.Length : 0;
            _runners = new ISkillRunner[count];

            var isChapterLevel = gameObject.scene.name.StartsWith(LevelScenePrefix, StringComparison.Ordinal);
            for (var i = 0; i < count; i++)
            {
                var def = _slots[i];
                if (def == null)
                {
                    SetSlotUnlocked(i, false);
                    continue;
                }

                _runners[i] = def.CreateRunner(context);
                _actions.ConfigureSkillSlot(i, def.ToSkillSpec());
                // R1: Throwing Knife (slot 1) is locked and hidden across Chapter 1 levels, but unlocked in sandboxes.
                var unlocked = !(isChapterLevel && i == ThrowingKnifeSlot);
                SetSlotUnlocked(i, unlocked);
            }

            _actions.RegisterSkillHooks(this);
        }

        private void OnEnable()
        {
            if (!_registeredReadout && !Services.TryGet<IPlayerSkillReadout>(out _))
            {
                Services.Register<IPlayerSkillReadout>(this);
                _registeredReadout = true;
            }
        }

        private void OnDisable()
        {
            if (_registeredReadout)
            {
                Services.Unregister<IPlayerSkillReadout>(this);
                _registeredReadout = false;
            }
        }

        private void OnDestroy()
        {
            if (_registeredReadout)
            {
                Services.Unregister<IPlayerSkillReadout>(this);
                _registeredReadout = false;
            }

            for (var i = 0; i < _knifePool.Length; i++)
            {
                if (_knifePool[i] != null)
                {
                    Destroy(_knifePool[i].gameObject);
                }
            }
        }

        void PlayerActions.ISkillHooks.OnSkillBegin(int slot)
        {
            if (slot >= 0 && slot < _runners.Length)
            {
                _runners[slot]?.Begin();
            }
        }

        void PlayerActions.ISkillHooks.OnSkillFixedTick(int slot, float dt, ActionPhase phase)
        {
            if (slot >= 0 && slot < _runners.Length)
            {
                _runners[slot]?.FixedTick(dt, phase);
            }
        }

        void PlayerActions.ISkillHooks.OnSkillEnd(int slot)
        {
            if (slot >= 0 && slot < _runners.Length)
            {
                _runners[slot]?.End();
            }
        }

        PlayerClip PlayerActions.ISkillHooks.GetSkillClip(int slot)
        {
            var def = GetSlotDefinition(slot);
            if (def != null)
            {
                return def.Clip;
            }

            return slot == 1 ? PlayerClip.SkillThrow : PlayerClip.SkillLunge;
        }
    }
}
