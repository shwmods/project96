using System;
using System.Collections.Generic;
using UnityEngine;

namespace Project96.Track
{
    /// <summary>
    /// Tracks sequential sector & lap progress for any racer GameObject passing through
    /// the oval's <see cref="TrackCheckpoint"/> gates.
    /// Subscribe to <see cref="OnCheckpointPassed"/> and <see cref="OnLapCompleted"/>
    /// from your future race manager or HUD.
    /// </summary>
    public sealed class TrackCheckpointSystem : MonoBehaviour
    {
        public struct RacerProgress
        {
            public int CurrentLap;
            public int LastCheckpointIndex;
            public float LapStartTime;
            public float BestLapTime;
            public float LastLapTime;
        }

        public event Action<GameObject, int> OnCheckpointPassed;
        public event Action<GameObject, int, float> OnLapCompleted;

        private readonly List<TrackCheckpoint> checkpoints = new List<TrackCheckpoint>();
        private readonly Dictionary<GameObject, RacerProgress> progressByRacer = new Dictionary<GameObject, RacerProgress>();

        public int CheckpointCount => checkpoints.Count;

        public void RegisterCheckpoints(IEnumerable<TrackCheckpoint> generatedCheckpoints)
        {
            checkpoints.Clear();
            if (generatedCheckpoints != null)
            {
                checkpoints.AddRange(generatedCheckpoints);
            }
            progressByRacer.Clear();
        }

        public bool TryGetProgress(GameObject racer, out RacerProgress progress)
        {
            if (racer == null)
            {
                progress = default;
                return false;
            }
            return progressByRacer.TryGetValue(racer, out progress);
        }

        public void ResetAllProgress()
        {
            progressByRacer.Clear();
        }

        internal void NotifyCheckpointEntered(TrackCheckpoint checkpoint, GameObject racer)
        {
            if (racer == null || checkpoints.Count == 0)
            {
                return;
            }

            if (!progressByRacer.TryGetValue(racer, out RacerProgress state))
            {
                state = new RacerProgress
                {
                    CurrentLap = 0,
                    LastCheckpointIndex = -1,
                    LapStartTime = Time.time,
                    BestLapTime = float.PositiveInfinity,
                    LastLapTime = 0f
                };
            }

            int expectedIndex = (state.LastCheckpointIndex + 1) % checkpoints.Count;
            if (checkpoint.CheckpointIndex != expectedIndex)
            {
                // First pass across Start/Finish before any checkpoint starts Lap 1 cleanly.
                if (state.LastCheckpointIndex == -1 && checkpoint.IsStartFinish)
                {
                    state.CurrentLap = 1;
                    state.LastCheckpointIndex = 0;
                    state.LapStartTime = Time.time;
                    progressByRacer[racer] = state;
                    OnCheckpointPassed?.Invoke(racer, 0);
                }
                return;
            }

            if (checkpoint.IsStartFinish)
            {
                if (state.CurrentLap > 0)
                {
                    float lapTime = Time.time - state.LapStartTime;
                    state.LastLapTime = lapTime;
                    if (lapTime < state.BestLapTime)
                    {
                        state.BestLapTime = lapTime;
                    }
                    int completedLap = state.CurrentLap;
                    state.CurrentLap++;
                    state.LapStartTime = Time.time;
                    state.LastCheckpointIndex = 0;
                    progressByRacer[racer] = state;

                    OnCheckpointPassed?.Invoke(racer, 0);
                    OnLapCompleted?.Invoke(racer, completedLap, lapTime);
                    return;
                }

                state.CurrentLap = 1;
                state.LapStartTime = Time.time;
            }

            state.LastCheckpointIndex = checkpoint.CheckpointIndex;
            progressByRacer[racer] = state;
            OnCheckpointPassed?.Invoke(racer, checkpoint.CheckpointIndex);
        }
    }
}
