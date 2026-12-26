using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// In-world "choose one" boon selection: up to three pickups in separate lanes, picked by steering into one
    /// while falling. Never pauses the game or touches input. The first touch wins and removes the rest; falling
    /// past all of them forfeits the offer.
    /// </summary>
    public class BoonChoiceRow : MonoBehaviour
    {
        [SerializeField] private BoonChoicePickup[] pickups;
        [SerializeField] private TMPro.TMP_Text header;

        /// <summary>Open space kept above and below the row's starting height, so the choice is never a dodge test.</summary>
        public const float ClearAbove = 6f;
        public const float ClearBelow = DriftDistance + 2.5f;

        private const float LaneX = 3.5f;       // Reachable even while hugging the shaft wall
        private const float DriftTriggerDistance = 14f;
        private const float DriftSpeed = 4f;      // Sinks slower than the player falls: buys reading time without slowing them
        private const float DriftDistance = 6f;
        private const float MissedDistance = 2f;
        private const float CloseDuration = 0.28f;

        public bool IsActive { get; private set; }
        public BoonChoicePickup[] Pickups => pickups;

        private BoonChoicePickup _claimed;
        private float _driftRemaining;
        private float _closeTimer;

        public void Show(DescentBoonConfig[] choices, float rowY)
        {
            transform.position = new Vector3(0f, rowY, 0f);
            _claimed = null;
            _driftRemaining = DriftDistance;
            _closeTimer = 0f;
            IsActive = true;
            gameObject.SetActive(true);

            var art = GameManager.Instance?.Art;
            for (int i = 0; i < pickups.Length; i++)
            {
                if (i < choices.Length) pickups[i].Show(choices[i], GetLaneX(i, choices.Length), art);
                else pickups[i].Hide();
            }
            SetHeaderAlpha(1f);
        }

        /// <summary>Removes the row immediately (menu, restart, death).</summary>
        public void Clear()
        {
            IsActive = false;
            _claimed = null;
            for (int i = 0; i < pickups.Length; i++) pickups[i].Hide();
            gameObject.SetActive(false);
        }

        public void TryClaim(BoonChoicePickup pickup)
        {
            var gm = GameManager.Instance;
            if (!IsActive || pickup.Boon == null || gm == null || gm.CurrentState != GameState.Playing) return;

            // Close before applying: a second pickup touched in the same physics step finds the row inactive
            _claimed = pickup;
            BeginClose();

            VfxManager.Instance?.Spawn(VfxType.PowerupActivate, pickup.transform.position);
            BiomeAtmosphereController.Instance?.EmitBurst(pickup.transform.position, pickup.Boon.accentColor, 14, 3.8f);
            GameEvents.RaiseSfxRequested(SfxType.PowerupCollect);
            MobileHaptics.MediumImpact();
            gm.SelectBoon(pickup.Boon);
        }

        private static float GetLaneX(int index, int count)
        {
            if (count == 1) return 0f;
            return Mathf.Lerp(-LaneX, LaneX, index / (count - 1f));
        }

        private void BeginClose()
        {
            IsActive = false;
            _closeTimer = CloseDuration;
            for (int i = 0; i < pickups.Length; i++) pickups[i].DisableTouch();
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.CurrentState != GameState.Playing) return;

            if (IsActive) TickOpen(gm);
            else TickClosing();
        }

        private void TickOpen(GameManager gm)
        {
            float above = gm.Player.transform.position.y - transform.position.y;
            if (above < -MissedDistance)
            {
                BeginClose();
                return;
            }

            if (_driftRemaining > 0f && above < DriftTriggerDistance)
            {
                float step = Mathf.Min(_driftRemaining, DriftSpeed * Time.deltaTime);
                _driftRemaining -= step;
                transform.position += Vector3.down * step;
            }
            for (int i = 0; i < pickups.Length; i++)
                pickups[i].SetBob(Mathf.Sin(Time.time * 4f + i * 1.3f) * 0.10f);
        }

        private void TickClosing()
        {
            _closeTimer -= Time.deltaTime;
            if (_closeTimer <= 0f)
            {
                Clear();
                return;
            }
            float t = _closeTimer / CloseDuration;
            for (int i = 0; i < pickups.Length; i++)
                pickups[i].SetLook(pickups[i] == _claimed ? Mathf.Lerp(1.6f, 1f, t) : t, t);
            SetHeaderAlpha(t);
        }

        private void SetHeaderAlpha(float alpha)
        {
            if (header != null) header.alpha = alpha;
        }
    }
}
