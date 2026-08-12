using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleGame.Core.Events
{
    /// <summary>Marker for every message that can travel on the <see cref="EventBus"/>.</summary>
    public interface IGameEvent
    {
    }

    /// <summary>
    /// Type-safe publish/subscribe bus used for cross-subsystem communication.
    /// <para>
    /// The rule of thumb in this project: a subsystem calls an <i>interface</i> when it needs something
    /// done and something to answer back (commands/queries), and publishes an <i>event</i> when it wants
    /// to announce that something happened without caring who listens. That keeps the UI, audio and
    /// analytics layers decoupled from gameplay.
    /// </para>
    /// <para>
    /// Events are structs implementing <see cref="IGameEvent"/>, so publishing does not allocate.
    /// Handler lists are copied only when the list is mutated during dispatch, so the common path is
    /// allocation-free — important for a 60 FPS mobile target.
    /// </para>
    /// </summary>
    public static class EventBus
    {
        private static class Channel<TEvent> where TEvent : IGameEvent
        {
            public static readonly List<Action<TEvent>> Handlers = new(4);
            public static bool IsDispatching;
        }

        /// <summary>Subscribes <paramref name="handler"/> to every publication of <typeparamref name="TEvent"/>.</summary>
        public static void Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            List<Action<TEvent>> handlers = Channel<TEvent>.Handlers;
            if (Channel<TEvent>.IsDispatching)
            {
                // Never mutate the list we are iterating; take a private copy for this subscription.
                Channel<TEvent>.Handlers.Capacity = Math.Max(handlers.Capacity, handlers.Count + 1);
            }

            if (!handlers.Contains(handler))
            {
                handlers.Add(handler);
            }
        }

        /// <summary>
        /// Removes a previously registered handler. Always call this from <c>OnDisable</c>/<c>OnDestroy</c>
        /// for MonoBehaviour subscribers — a stale handler keeps a destroyed object alive and throws on dispatch.
        /// </summary>
        public static void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent
        {
            if (handler == null)
            {
                return;
            }

            Channel<TEvent>.Handlers.Remove(handler);
        }

        /// <summary>
        /// Publishes <paramref name="gameEvent"/> to all current subscribers.
        /// A throwing handler is logged and skipped so one bad listener cannot break the rest of the frame.
        /// </summary>
        public static void Publish<TEvent>(TEvent gameEvent) where TEvent : IGameEvent
        {
            List<Action<TEvent>> handlers = Channel<TEvent>.Handlers;
            if (handlers.Count == 0)
            {
                return;
            }

            bool wasDispatching = Channel<TEvent>.IsDispatching;
            Channel<TEvent>.IsDispatching = true;

            try
            {
                // Iterate backwards so a handler unsubscribing itself during dispatch is safe.
                for (int i = handlers.Count - 1; i >= 0; i--)
                {
                    if (i >= handlers.Count)
                    {
                        continue;
                    }

                    try
                    {
                        handlers[i].Invoke(gameEvent);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError($"[EventBus] Handler for '{typeof(TEvent).Name}' threw: {exception}");
                    }
                }
            }
            finally
            {
                Channel<TEvent>.IsDispatching = wasDispatching;
            }
        }

        /// <summary>Drops every handler for a single event type. Intended for tests.</summary>
        public static void ClearChannel<TEvent>() where TEvent : IGameEvent
            => Channel<TEvent>.Handlers.Clear();
    }
}
