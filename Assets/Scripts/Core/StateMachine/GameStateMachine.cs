using System;
using System.Collections.Generic;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Core.StateMachine
{
    /// <summary>
    /// One application state. Implementations are plain C# classes owned by the GameManager — not
    /// MonoBehaviours — so they are unit-testable and carry no scene dependencies.
    /// </summary>
    public interface IGameState
    {
        /// <summary>The state this implementation represents.</summary>
        GameState Id { get; }

        /// <summary>Called once when the machine enters this state.</summary>
        void Enter(GameState previousState);

        /// <summary>Called once when the machine leaves this state.</summary>
        void Exit(GameState nextState);
    }

    /// <summary>
    /// A finite state machine for the application flow, with an explicit transition table.
    /// <para>
    /// Making legal transitions data rather than scattered <c>if</c> statements means an illegal flow
    /// (e.g. Playing → MainMenu without passing through Loading) fails loudly in development instead of
    /// leaving the game in an inconsistent half-torn-down state.
    /// </para>
    /// </summary>
    public sealed class GameStateMachine
    {
        private readonly Dictionary<GameState, IGameState> _states = new(12);
        private readonly Dictionary<GameState, HashSet<GameState>> _transitions = new(12);

        /// <summary>The state the machine is currently in.</summary>
        public GameState CurrentState { get; private set; } = GameState.None;

        /// <summary>Raised after a successful transition. Mirrors <see cref="GameStateChangedEvent"/> for local listeners.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>Registers a state implementation and the set of states it is allowed to move to.</summary>
        public void RegisterState(IGameState state, params GameState[] allowedTransitions)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            _states[state.Id] = state;
            _transitions[state.Id] = new HashSet<GameState>(allowedTransitions ?? Array.Empty<GameState>());
        }

        /// <summary>True when moving from the current state to <paramref name="target"/> is legal.</summary>
        public bool CanTransitionTo(GameState target)
        {
            if (CurrentState == GameState.None)
            {
                return true;
            }

            return _transitions.TryGetValue(CurrentState, out HashSet<GameState> allowed) && allowed.Contains(target);
        }

        /// <summary>
        /// Moves to <paramref name="target"/>, running Exit on the old state and Enter on the new one.
        /// Returns false and logs when the transition is not permitted or the target is unregistered.
        /// </summary>
        public bool TransitionTo(GameState target)
        {
            if (target == CurrentState)
            {
                return true;
            }

            if (!_states.ContainsKey(target))
            {
                Debug.LogError($"[GameStateMachine] No handler registered for state '{target}'.");
                return false;
            }

            if (!CanTransitionTo(target))
            {
                Debug.LogWarning($"[GameStateMachine] Illegal transition '{CurrentState}' -> '{target}' was blocked.");
                return false;
            }

            GameState previous = CurrentState;
            if (previous != GameState.None && _states.TryGetValue(previous, out IGameState previousState))
            {
                previousState.Exit(target);
            }

            CurrentState = target;
            _states[target].Enter(previous);

            StateChanged?.Invoke(previous, target);
            EventBus.Publish(new GameStateChangedEvent(previous, target));
            return true;
        }
    }
}
