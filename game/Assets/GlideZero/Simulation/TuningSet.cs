namespace GlideZero.Simulation
{
    /// <summary>
    /// Every gameplay number of the simulation. Units are metres, seconds and m/s;
    /// fields named Factor, Multiplier, Fraction or Bonus are plain ratios.
    /// </summary>
    public sealed class TuningSet
    {
        // Speed
        public float BaseMaxSpeed = 28f;
        public float MaxSpeedBonusAtFullStat = 0.012f;
        public float BaseAccel = 9f;
        public float AccelBonusAtFullStat = 0.2f;
        public float ReverseMaxSpeed = 8f;
        public float BrakeDecel = 25f;
        public float CoastDecel = 3f;

        // Handling
        /// <summary>
        /// Per second: how quickly the board's turn follows the steering, which takes about
        /// 1/Grip seconds.
        /// </summary>
        public float BaseGrip = 6f;
        public float GripBonusAtFullStat = 0.25f;
        /// <summary>
        /// The most sideways acceleration a turn can ask for: full steer turns the board at no
        /// more than MaxLateralAccel / speed rad/s.
        /// </summary>
        public float BaseMaxLateralAccel = 30f;
        public float LateralAccelBonusAtFullStat = 0.06f;
        /// <summary>Rad/s full steer turns the board at, where the cornering grip allows it.</summary>
        public float SteerTurnRate = 2.2f;
        /// <summary>The board never points further than this from the path's direction.</summary>
        public float MaxHeadingDegrees = 75f;
        public float AirControl = 0.3f;
        /// <summary>
        /// 0 to 1: how strongly the board's heading settles back along the road on its own, at
        /// SteerAssist × RiderMotor.AssistRateAtFull per second. Too weak to take a corner for
        /// the rider; 0 leaves the heading entirely to the steering.
        /// </summary>
        public float SteerAssist = 0.15f;

        // Sliding (street rules)
        /// <summary>The nose turns at once and the travel follows it; off, the board goes where it points.</summary>
        public bool Slides = false;
        /// <summary>Seconds the travel takes to catch up with the nose.</summary>
        public float SlipCatchUpSeconds = 0.25f;
        public float SlipperyCatchUpSeconds = 0.6f;
        public float IceCatchUpSeconds = 1.8f;
        /// <summary>The nose never leads the travel by more than this.</summary>
        public float MaxSlipDegrees = 30f;
        public float MaxSlipperySlipDegrees = 50f;
        /// <summary>The share of top speed a board sliding fully sideways loses; at a smaller angle, by its sine.</summary>
        public float SlideSpeedLoss = 0.47f;
        /// <summary>m/s² at which a sliding board falls to that lower top speed.</summary>
        public float SlideDecel = 6f;

        // Kick drift (street rules)
        /// <summary>A tap of the brake while steering starts a drift.</summary>
        public bool KickDrift = false;
        public float DriftMinSpeed = 10f;
        /// <summary>Slower than this, a drift ends unpaid.</summary>
        public float DriftEndSpeed = 8f;
        /// <summary>How far the nose points into a drift: at no steer, and at full steer.</summary>
        public float DriftMinSlipDegrees = 35f;
        public float DriftMaxSlipDegrees = 50f;
        /// <summary>Degrees per second a drift turns the travel at: at no steer, and at full steer.</summary>
        public float DriftWideTurnDegrees = 60f;
        public float DriftTightTurnDegrees = 120f;
        /// <summary>Degrees per second the nose swings into a drift.</summary>
        public float DriftSwingDegrees = 240f;
        /// <summary>As SlideSpeedLoss, in a drift.</summary>
        public float DriftSpeedLoss = 0.25f;
        /// <summary>The share of DriftSpeedLoss that full cornering takes away.</summary>
        public float DriftLossCutAtFullStat = 0.55f;
        /// <summary>The steering must be centred this long to end a drift.</summary>
        public float DriftLetGoSeconds = 0.1f;
        /// <summary>Seconds of drifting round a bend that earn the first and the second boost, and those boosts' seconds.</summary>
        public float DriftFirstSeconds = 0.6f;
        public float DriftSecondSeconds = 1.3f;
        public float DriftFirstBoost = 0.5f;
        public float DriftSecondBoost = 1f;
        /// <summary>No boost for a drift that turned less than this round a bend.</summary>
        public float DriftLeastTurnDegrees = 40f;
        /// <summary>The longest press that is a tap; longer, it brakes.</summary>
        public float KickSeconds = 0.2f;
        /// <summary>The least steer a tap kicks with.</summary>
        public float KickSteer = 0.3f;

        // Walls and bumps
        /// <summary>
        /// The fraction of speed a hit takes is WallHitLossHeadOn × (1 − cos(90° × angle / MaxHeadingDegrees))^WallHitLossExponent,
        /// the angle being between the rider's direction of travel and the wall: a hit at the
        /// max heading is head-on. The exponent shapes the curve between: higher makes shallow
        /// hits cheaper. With 0.9 and 1.05: about 2% at a 10° graze, 35% at 45° and 90% at 75°.
        /// </summary>
        public float WallHitLossHeadOn = 0.9f;
        public float WallHitLossExponent = 1.05f;
        /// <summary>
        /// m/s² taken off a rider's forward speed on every tick of wall contact, on top of
        /// the hit that starts it; never below 0. 0 makes leaning on a wall free.
        /// </summary>
        public float WallScrapeDecel = 4f;
        public float RiderHalfWidth = 0.5f;
        public float BumpRadius = 0.8f;

        // Heavy hits (street rules)
        /// <summary>Hits scrape, stumble or throw the rider off by their angle, and riders shove each other.</summary>
        public bool HeavyHits = false;
        /// <summary>Below this angle between the travel and the surface a hit only scrapes; from FallDegrees on, the rider falls.</summary>
        public float ScrapeDegrees = 20f;
        public float FallDegrees = 50f;
        /// <summary>Slower than this, a hit only scrapes.</summary>
        public float HitLeastSpeed = 6f;
        public float StumbleSeconds = 0.4f;
        public float StumbleSpeedFactor = 0.5f;
        /// <summary>The share of the steering left while stumbling.</summary>
        public float StumbleSteer = 0.3f;
        public float FallSpeedFactor = 0.2f;
        /// <summary>Seconds after getting up in which the rider stumbles instead of falling again.</summary>
        public float FallProtectionSeconds = 1.5f;
        /// <summary>Seconds after a shove in which hitting something at ShoveFallSpeed or more is a fall.</summary>
        public float ShovedSeconds = 0.6f;
        public float ShoveFallSpeed = 12f;
        /// <summary>How much harder, in m/s sideways, one rider must push to throw the other aside.</summary>
        public float ShoveLeastSpeed = 2f;
        public float ShoveDriftFactor = 1.5f;
        public float ShovedSpeedFactor = 0.85f;
        /// <summary>The share of a stumble's and a fall's seconds and of a stumble's lost speed, and of a shove's push, that full balance takes away.</summary>
        public float RecoveryCutAtFullStat = 0.6f;
        public float ShoveCutAtFullStat = 0.4f;
        /// <summary>Riders touch when closer than twice this side by side; one behind the other, twice BumpRadius.</summary>
        public float BumpHalfWidth = 0.95f;

        // Obstacles
        public float BarrelTippedSeconds = 10f;
        /// <summary>How long the board skates on after ice, and has little grip after water.</summary>
        public float IceSeconds = 1f;
        public float WetSeconds = 0.6f;
        /// <summary>Degrees per second at which ice swings the nose out, how far, and how long after leaving it.</summary>
        public float IceSwingRate = 110f;
        public float IceSwingDegrees = 40f;
        public float IceSwingSeconds = 0.2f;
        /// <summary>m/s² water takes off a rider, down to WaterLeastSpeed.</summary>
        public float WaterDecel = 24f;
        public float WaterLeastSpeed = 8f;
        /// <summary>The share of a drift's turn left on ice and after water.</summary>
        public float SlickDriftTurn = 0.45f;
        /// <summary>The share of speed left after bouncing off a stack of tyres.</summary>
        public float TyreBounceSpeedFactor = 0.7f;

        // Jumps and tricks
        public float Gravity = 20f;
        public float TakeoffWindowBefore = 0.35f;
        public float TakeoffWindowAfter = 0.2f;
        public float LandingToleranceBase = 0.05f;
        public float LandingToleranceAtFullBalance = 0.15f;
        public float CrashSeconds = 0.6f;
        public float CrashSpeedFactor = 0.4f;

        // Boost
        public float BoostSpeedMultiplier = 1.4f;
        public float BoostAccelMultiplier = 1.5f;
        public float BoostSecondsPerTrickSecond = 2.1f;
        public float MaxStoredBoost = 4f;
        public float BoostChargeSeconds = 1.5f;
        public float BoostPadSeconds = 1.0f;

        // Race
        public float FallRespawnSeconds = 1.0f;
        public float FinishTimeoutSeconds = 30f;
        public float CountdownSeconds = 3f;
        public float TimeAttackCapSeconds = 600f;

        // Items
        public float ItemBoxRespawnSeconds = 3f;
        public float PickupRadius = 1.5f;
        public float ShockwaveRadius = 12f;
        public float WobbleSeconds = 0.8f;
        public float WobbleSpeedFactor = 0.6f;
        public float SlickLifetime = 20f;
        public float SlickArmSeconds = 1f;
        public float SpinSeconds = 0.8f;
        public float SpinSpeedFactor = 0.5f;
        public float ShieldSeconds = 15f;
        public float BoostItemSeconds = 1.5f;

        // Perks (street rules)
        /// <summary>From the press to the wave; 0 for at once.</summary>
        public float ShockwaveWindupSeconds = 0f;
        /// <summary>m/s sideways a wave throws riders aside at.</summary>
        public float ShockwaveShoveSpeed = 5f;
        /// <summary>Seconds after a perk's hit, or a shield's block, in which no other perk hits.</summary>
        public float PerkProtectionSeconds = 0f;
        /// <summary>A new slick does nothing to anyone this long; to its owner, for SlickArmSeconds.</summary>
        public float SlickArmForAllSeconds = 0f;
        public float LightningHitChance = 0.75f;
        public float LightningSpeedFactor = 0.5f;
        /// <summary>How fast the ball flies, within the least and most seconds it may take.</summary>
        public float LightningMetresPerSecond = 80f;
        public float LightningLeastSeconds = 0.5f;
        public float LightningMostSeconds = 1.5f;

        /// <summary>
        /// The street rules: slower than the classic ones, sharper to steer, and sliding.
        /// Riders are twice as big, so they need more room.
        /// </summary>
        public static TuningSet Street() => new TuningSet
        {
            BaseMaxSpeed = 24f,
            BoostSpeedMultiplier = 1.25f,
            SteerTurnRate = 1.6f,
            BaseMaxLateralAccel = 38f,
            BaseGrip = 10f,
            CrashSeconds = 1f,
            RiderHalfWidth = 1f,
            BumpRadius = 1.6f,
            Slides = true,
            KickDrift = true,
            HeavyHits = true,
            // So that a full stat of any kind is worth about 2 s in 2 minutes: see StatWorthTests.
            MaxSpeedBonusAtFullStat = 0.018f,
            AccelBonusAtFullStat = 0.46f,
            LateralAccelBonusAtFullStat = 0.08f,
            // Long races, and falls: a bronze ride against Hard rivals must still count.
            FinishTimeoutSeconds = 60f,
            PickupRadius = 1.8f,
            ShockwaveRadius = 10f,
            ShockwaveWindupSeconds = 0.5f,
            PerkProtectionSeconds = 2f,
            SlickArmForAllSeconds = 0.6f,
            SpinSpeedFactor = 0.65f,
            ShieldSeconds = 8f,
            BoostItemSeconds = 2f,
        };

        /// <summary>The shipped numbers of a kind of track.</summary>
        public static TuningSet For(RidingRules rules) => rules == RidingRules.Street ? Street() : new TuningSet();

        /// <summary>An independent copy. Every field is a value type, so a memberwise copy is enough.</summary>
        public TuningSet Clone() => (TuningSet)MemberwiseClone();

        /// <summary>True when every number is the one shipped for these rules.</summary>
        public bool EqualsDefaults(RidingRules rules = RidingRules.Classic)
        {
            var defaults = For(rules);
            foreach (var field in typeof(TuningSet).GetFields())
                if (!field.GetValue(this).Equals(field.GetValue(defaults))) return false;
            return true;
        }
    }
}
