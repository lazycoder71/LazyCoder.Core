#if LAZYCODER_ALINE

using UnityEngine;
using Drawing;

namespace LazyCoder.Core
{
    public class MonoBaseGizmos : MonoBehaviourGizmos, IMonoTick
    {
        private GameObject _gameObject;

        private Transform _transform;

        private bool _isStarted = false;

        // Same registration as MonoBase, only the phases this type overrides
        private MonoTickPhase _tickPhases;
        private bool _isTickPhasesRead;

        private int _tickSlot = -1;
        private int _lateTickSlot = -1;
        private int _fixedTickSlot = -1;

        public Transform TransformCached
        {
            get
            {
                if (!_transform)
                    _transform = transform;

                return _transform;
            }
        }

        public GameObject GameObjectCached
        {
            get
            {
                if (!_gameObject)
                    _gameObject = gameObject;

                return _gameObject;
            }
        }

        protected virtual void OnEnable()
        {
            // Prevents tick functions called before "Start"
            if (!_isStarted)
                return;

            RegisterTick();
        }

        protected virtual void OnDisable()
        {
            if (!_isStarted)
                return;
            
            UnregisterTick();
        }

        protected virtual void Start()
        {
            _isStarted = true;

            RegisterTick();
        }

        private void RegisterTick()
        {
            if (!_isTickPhasesRead)
            {
                _tickPhases = MonoTick.GetPhases(GetType(), typeof(MonoBaseGizmos));
                _isTickPhasesRead = true;
            }

            if (_tickPhases == MonoTickPhase.None)
                return;

            MonoCallback.SafeInstance.Register(this, _tickPhases);
        }

        private void UnregisterTick()
        {
            if (_tickPhases == MonoTickPhase.None || MonoCallback.IsDestroyed)
                return;

            MonoCallback instance = MonoCallback.Instance;

            if (instance != null)
                instance.Unregister(this, _tickPhases);
        }

        void IMonoTick.InvokeTick(MonoTickPhase phase)
        {
            switch (phase)
            {
                case MonoTickPhase.Update:
                    Tick();
                    break;
                case MonoTickPhase.LateUpdate:
                    LateTick();
                    break;
                case MonoTickPhase.FixedUpdate:
                    FixedTick();
                    break;
            }
        }

        int IMonoTick.GetTickSlot(MonoTickPhase phase)
        {
            return phase switch
            {
                MonoTickPhase.Update => _tickSlot,
                MonoTickPhase.LateUpdate => _lateTickSlot,
                MonoTickPhase.FixedUpdate => _fixedTickSlot,
                _ => -1,
            };
        }

        void IMonoTick.SetTickSlot(MonoTickPhase phase, int slot)
        {
            switch (phase)
            {
                case MonoTickPhase.Update:
                    _tickSlot = slot;
                    break;
                case MonoTickPhase.LateUpdate:
                    _lateTickSlot = slot;
                    break;
                case MonoTickPhase.FixedUpdate:
                    _fixedTickSlot = slot;
                    break;
            }
        }

        protected virtual void Tick()
        {
        }

        protected virtual void LateTick()
        {
        }

        protected virtual void FixedTick()
        {
        }
    }
}

#endif