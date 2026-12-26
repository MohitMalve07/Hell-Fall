using System.Collections.Generic;
using UnityEngine;

namespace HellFall
{
    public struct EncounterEvent
    {
        public bool IsBoss;
        public int BossIndex;
        public int DepthMeters;
    }

    /// <summary>
    /// Runs the depth milestones from DifficultyConfig as one ordered queue. Only one event runs at a time, and the
    /// next one waits for the configured gap after the previous one ends. An event that comes due late (long boss
    /// fight, very fast fall) is postponed, never skipped, repeated or stacked on another.
    /// </summary>
    public class EncounterScheduler
    {
        private readonly List<EncounterEvent> _events = new List<EncounterEvent>(16);
        private int _next;
        private int _earliestDepth;
        private int _minGap;

        public bool IsRunning { get; private set; }
        public bool HasNext => _next < _events.Count;
        public EncounterEvent Next => _events[_next];
        public int NextDueDepth => Mathf.Max(_events[_next].DepthMeters, _earliestDepth);

        public void Reset(DifficultyConfig config)
        {
            _events.Clear();
            _next = 0;
            _earliestDepth = 0;
            _minGap = config != null ? config.minEventGapMeters : 0;
            IsRunning = false;
            if (config == null) return;

            if (config.boonDepths != null)
                foreach (int depth in config.boonDepths)
                    _events.Add(new EncounterEvent { DepthMeters = depth });
            if (config.bossMilestones != null)
                foreach (var boss in config.bossMilestones)
                    _events.Add(new EncounterEvent { IsBoss = true, BossIndex = boss.bossIndex, DepthMeters = boss.depthMeters });
            _events.Sort((a, b) => a.DepthMeters.CompareTo(b.DepthMeters));
        }

        /// <summary>Takes the next event off the queue and marks it as running.</summary>
        public EncounterEvent Begin()
        {
            IsRunning = true;
            return _events[_next++];
        }

        public void End(int depthMeters)
        {
            IsRunning = false;
            _earliestDepth = depthMeters + _minGap;
        }
    }
}
