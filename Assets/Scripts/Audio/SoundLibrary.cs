using System;
using UnityEngine;

namespace CoopGame
{
    /// <summary>The sounds of the menus and the UI, see <see cref="SoundManager"/>.</summary>
    public enum UiSound { Hover, Click, Back, Tab, Tick, Confirm, Cancel, Start, Notify }

    /// <summary>Hits of the players' weapons and their projectiles and the enemies' swings and blows, heard where they happen (see <see cref="SoundManager.PlayImpact"/>).
    /// New ones go at the end (the library stores the numbers).</summary>
    public enum ImpactSound
    {
        WrenchHit, WrenchSlam, WrenchClang, BulletHit, BulletRicochet, Pellets, DiscHit, Explosion,
        FreezeBounce, FreezeShatter, WhipCrack, ShockZap, RobotLand,
        // enemies: swings (heard as the blow starts) and hits (as it lands)
        SwordSwing, SwordHit, BatonSwing, BatonHit, BashSwing, BashHit, PunchSwing, PunchHit, LeapJump, LeapHit,
        RevolverShot, PistolShot, MortarLaunch,
        DynamiteBlast,
        // pickups absorbed by a player
        BoltPickup, HealthPickup,
        // gas trap: hissing while armed, the burst of the cloud
        GasArm, GasBurst,
        // breakables: crates breaking apart, a hit bouncing off a metal crate
        WoodBreak, MetalCrateHit, MetalBreak, GlassBreak,
        // controls: buttons pressed in and let out, levers pulled, locking at the end, springing back
        ButtonPress, ButtonRelease, LeverPull, LeverClunk, LeverReturn,
        // spike trap: tips rattling while armed, blades shooting out, sliding back in
        SpikeArm, SpikeShoot, SpikeRetract,
        // moving mechanisms (loops follow the speed, see MoveSound/SoundLoop): stone blocks dragged, geared bridges,
        // the knock when they stop; the tearable barrier straining and snapping
        MoveStoneLoop, MoveGearLoop, MoveStopStone, MoveStopMetal, BarrierStrainLoop, BarrierSnap,
        // co-op lift: doors sliding open, slamming shut, the motor starting, running (loop), arriving with a chime
        ElevatorDoor, ElevatorDoorSlam, ElevatorStart, ElevatorMotorLoop, ElevatorArrive,
        // heavy iron gates (lever gate, hold gate): the latch letting go, the chain winch (loop), stopping at the top, slamming down
        GateUnlatch, GateChainLoop, GateTopClank, GateSlam,
        // jump pads: the automatic pad's steel plate kicking up, the wound pad's spring letting go
        JumpPadLaunch, JumpPadSpringLaunch,
        // a wooden box dragged over the ground (loop) and coming to rest
        MoveWoodLoop, MoveStopWood,
        // the wrench's magic grab beam: latching on, humming while it holds (loop), letting go
        BeamLatch, BeamHumLoop, BeamRelease,
        // ammo taken from a refill pad: sucked in, the magazine snapping home, rounds rattling
        AmmoPickup,
        // the player's voice (male / female body): a grunt when hurt, a groan when going down
        PlayerHurtMale, PlayerHurtFemale, PlayerDownMale, PlayerDownFemale,
        // the players' footsteps, 3 variants for each surface they walk on (see Footsteps; order = FootSurface)
        FootGrass1, FootGrass2, FootGrass3, FootSand1, FootSand2, FootSand3, FootMetal1, FootMetal2, FootMetal3,
        FootWood1, FootWood2, FootWood3, FootStone1, FootStone2, FootStone3, FootConcrete1, FootConcrete2, FootConcrete3,
        // water: falling in, diving under from the surface, coming up (and the breath after it), climbing out, the sound
        // under water (loop, heard by the diver)
        WaterSplashIn, WaterDive, WaterSurface, WaterGaspMale, WaterGaspFemale, WaterExit, UnderwaterLoop,
        // satellite antennas: turning on the ring (loop), the dish tilting (loop), a motor starting, stopping, aimed and locked
        SatTurnLoop, SatTiltLoop, SatMotorStart, SatMotorStop, SatLock,
        // the rope zipline: grabbing it, sliding down (loop), letting go at the bottom
        ZipGrab, ZipRideLoop, ZipRelease,
        // water pouring from pipes: the pipe spitting out the first water, the rush at the mouth (loop), the stream hitting
        // the ground (loop) or plunging into water (loop)
        PipeWaterStart, PipeGushLoop, PipeFallGroundLoop, PipeFallPoolLoop,
        // breakable rock piles (Rubble): struck (3 variants), giving way
        RockHit1, RockHit2, RockHit3, RockBreak,
        // ambience (see AmbientSound): beds (2D loops, mixed by the scene and where the listener is) and sounds heard
        // now and then somewhere around (birds, gulls, drips, creaks, clanks, steam, chains, pigeons, a far bell, pebbles)
        AmbWindLoop, AmbSeaLoop, AmbCaveLoop, AmbHullLoop, AmbCityLoop, AmbMachineLoop, AmbRoomLoop,
        AmbBird1, AmbBird2, AmbBird3, AmbGull, AmbDrip1, AmbDrip2, AmbCreak1, AmbCreak2, AmbMetalClank, AmbSteamHiss,
        AmbChainRattle, AmbPigeon, AmbBell, AmbPebbles,
        // broken pipes moved by the wrench beam (RepairablePipe): dragged through the air (loop), breaking loose, snapping into the slot
        PipeMoveLoop, PipeBudge, PipeSnap,
        // the Act 3 serpent boss (SerpentBossAnimator, BossFight): bursting out of the ground, roaring, its body shifting
        // (loop), hissing as it charges, spitting a fireball, the fireball flying (loop) and bursting, a fire volcano
        // warning, erupting and roaring (loop), hurt (2), a segment torn off, its pain roar, the last roar, collapsing
        SerpentEmerge, SerpentRoar, SerpentSlitherLoop, SerpentHiss, SerpentSpit, FireballLoop, FireballBurst,
        VolcanoWarn, VolcanoBurst, VolcanoLoop, SerpentHurt1, SerpentHurt2, SerpentLimbBreak, SerpentPainRoar,
        SerpentDeathRoar, SerpentCollapse,
        // the armoured serpent (A5): a hit on the armour (2), a plate torn off, the plates clinking as it moves (loop), dropping onto the ship
        SerpentArmorHit1, SerpentArmorHit2, SerpentArmorBreak, SerpentArmorRattleLoop, SerpentLand,
        // the Act 7 toxic brother boss (ToxicBoss, ToxicBossFx, BrotherBossAnimator; clips by Build Toxic Boss Sounds):
        // forming out of goo on a pillar, dissolving, hurt (3 voices), a hit bouncing off his shield, the shield of
        // orbiting plates humming (loop), the rage roar between phases, the gas blast as a phase starts, a mocking laugh
        ToxAppear, ToxVanish, ToxHurt1, ToxHurt2, ToxHurt3, ToxShieldDeflect, ToxShieldLoop, ToxRageRoar, ToxPhaseBurst, ToxTaunt,
        // phase 1: goo gathering in the claw, the glob slung, flying (loop), splatting (2), drips off the claws, the
        // puddles bubbling (loop), acid frying under a player's feet, the puddles boiling away at the end
        ToxGlobWindup, ToxGlobThrow, ToxGlobFlyLoop, ToxGlobSplat1, ToxGlobSplat2, ToxGooDrip, ToxPuddleLoop, ToxAcidSizzle, ToxPuddleEvaporate,
        // phase 2: the vents bubbling as the warning, the chime of the safe pillar, the boss calling the gas, the vents
        // blasting, the cloud churning (loop), the boss brewing gas at his chest (loop)
        ToxGasWarn, ToxGasSafeChime, ToxGasCall, ToxGasEruption, ToxGasCloudLoop, ToxBrewLoop,
        // phase 3: an acid laser lighting up, buzzing (loop), burning where it hits (loop), dying out; claws crackling
        ToxLaserIgnite, ToxLaserLoop, ToxLaserBurnLoop, ToxLaserFizzle, ToxClawCrackle,
        // phase 4: the side walls grinding in (loop) and slamming home, tentacles bursting out of the floor, writhing
        // (loop), rearing back, slamming down (2)
        ToxWallGrindLoop, ToxWallSlam, ToxTentacleEmerge, ToxTentacleLoop, ToxTentacleRear, ToxTentacleSlam1, ToxTentacleSlam2,
        // phase 5: a pillar crumbling, the barrier surging up, humming (loop), tearing apart, the core's heartbeat, its
        // wet breathing (loop), hurt (2), bursting; the rays' drone (loop), sizzle near them (loop), a ray sweeping past;
        // the floor cracking before a spike, the spike erupting (2), sliding back; the goo stream from the core (loop)
        ToxPillarCrumble, ToxBarrierRise, ToxBarrierLoop, ToxBarrierCollapse, ToxCoreHeartbeat, ToxCoreLoop, ToxCoreHurt1, ToxCoreHurt2, ToxCoreBurst,
        ToxRayHumLoop, ToxRaySizzleLoop, ToxRayPass, ToxSpikeWarn, ToxSpikeErupt1, ToxSpikeErupt2, ToxSpikeSlurp, ToxChannelLoop,
        // the end: stunned when the core bursts, furious after it, the death scream, collapsing, dissolving, bursting
        ToxStunned, ToxFury, ToxDeathScream, ToxCollapse, ToxDissolve, ToxDeathBurst,
        // the Act 7 final boss, the protagonist on the stone-and-iron golem with a jetpack (FinalBoss, FinalBossCubeFx;
        // clips by Build Final Boss Sounds): its battle cry, hurt (3), a hit bouncing off while it can't be hurt, the
        // crack of armour as a phase breaks, the roar between phases and the cave shaking after it
        FbBattleCry, FbHurt1, FbHurt2, FbHurt3, FbArmorDeflect, FbPhaseBreak, FbRoar, FbCaveRumble,
        // the jetpack: roaring thrust (loop), catching fire, backfiring (2), cutting out, taking off, landing on it,
        // exploding (phase 1 to 2), the broken pack smoking and crackling (loop), a fist thumping it back to life
        FbJetLoop, FbJetIgnite, FbJetBackfire1, FbJetBackfire2, FbJetCutoff, FbJetLiftoff, FbJetLand, FbJetExplode, FbJetSmokeLoop, FbJetThump,
        // the pistol: charging before a salvo, shots (2), a casing on the floor, a shot flying past, a shot hitting;
        // the lock-on mark over a player, aiming from the air
        FbGunCharge, FbGunShot1, FbGunShot2, FbCasing, FbShotWhiz, FbShotImpact, FbTargetLock, FbAimLock,
        // phase 2: crashing down without the jetpack, the leap (power in the fists, the push off, the red mark, the
        // slam), the shockwave rolling over the floor (loop) and breaking on a column; the charge (pawing, snorting,
        // the red lane, the rush (loop), stomps (2), crashing into a column, skidding to a stop, dazed after it)
        FbFallCrash, FbLeapWindup, FbLeapLaunch, FbMarkWarn, FbLeapSlam, FbWaveLoop, FbWaveBreak,
        FbChargePaw, FbSnort, FbLaneWarn, FbChargeLoop, FbStomp1, FbStomp2, FbChargeCrash, FbChargeSkid, FbDazed,
        // phase 3: spent on the ground (steam), the bombs (tossed up, fuses fizzing (loop), beeping, whistling down,
        // blowing up, the rest of the volley), the dive (locking on, screaming down, the crater), the jetpack
        // overloading (the surge, arcing (loop), zaps (2)), getting up out of the crater
        FbVentSteam, FbBombToss, FbBombFuseLoop, FbBombBeep, FbBombWhistle, FbBombBlast, FbBombBarrage,
        FbDiveLock, FbDiveScream, FbDiveImpact, FbOverloadStart, FbOverloadLoop, FbArcZap1, FbArcZap2, FbGetUp,
        // phase 4: the blades growing out of the fists, their glint, the slash; the whirl (loop), a blade scraping a
        // column, the knives' flight paths showing, the volley, a knife flying past, sticking in a wall (2), knives in
        // flight (loop), calling them back, their rattle in the walls, the yank, catching them
        FbBladeGrow, FbBladeGlint, FbBladeSlash, FbSpinLoop, FbSpinClash, FbKnifeWarn, FbKnifeVolley, FbKnifeWhiz,
        FbKnifeThunk1, FbKnifeThunk2, FbKnifeFlyLoop, FbPullCall, FbKnivesRattle, FbPullYank, FbKnifeCatch,
        // beaten: the last roar, the knees hitting the floor, the wreck smoking and sparking (loop)
        FbDefeatRoar, FbKneelThud, FbDefeatSmokeLoop,
    }

    /// <summary>
    /// What <see cref="SoundManager"/> plays: the music of each scene and the UI sounds. One asset,
    /// Resources/SoundLibrary (the test one is made by Tools/CoopGame/Audio/Build Test Sounds).
    /// The music of a scene: its entry in <see cref="sceneMusic"/>, else <see cref="menuMusic"/> in the menu scene,
    /// else <see cref="levelMusic"/>. An entry with no clip = silence in that scene.
    /// </summary>
    [CreateAssetMenu(menuName = "CoopGame/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public class SceneMusic
        {
            public string scene;
            public AudioClip clip;
        }

        [Serializable]
        public class UiClip
        {
            public UiSound sound;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("Random pitch +- this, so a repeated sound is not the same each time.")]
            [Range(0f, 0.3f)] public float pitchJitter;
        }

        [Header("Music")]
        public string menuScene = "MainMenu";
        public AudioClip menuMusic;
        [Tooltip("Music of every other scene without its own entry.")]
        public AudioClip levelMusic;
        public SceneMusic[] sceneMusic = new SceneMusic[0];
        [Range(0f, 1f)] public float musicGain = 0.7f;
        [Tooltip("Seconds of the cross-fade when the music changes.")]
        public float crossFade = 1.5f;

        [Serializable]
        public class ImpactClip
        {
            public ImpactSound sound;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0f, 0.3f)] public float pitchJitter = 0.08f;
            [Tooltip("Heard up to this far (metres, linear fall-off).")]
            public float maxDistance = 40f;
        }

        [Header("UI")]
        public UiClip[] ui = new UiClip[0];
        [Range(0f, 1f)] public float uiGain = 0.8f;

        public AudioClip MusicFor(string scene)
        {
            foreach (var m in sceneMusic)
                if (m != null && m.scene == scene) return m.clip;
            return scene == menuScene ? menuMusic : levelMusic;
        }

        [Header("Weapon impacts")]
        public ImpactClip[] impacts = new ImpactClip[0];
        [Range(0f, 1f)] public float impactGain = 1f;

        public ImpactClip Impact(ImpactSound sound)
        {
            foreach (var c in impacts)
                if (c != null && c.sound == sound) return c;
            return null;
        }

        public UiClip Ui(UiSound sound)
        {
            foreach (var u in ui)
                if (u != null && u.sound == sound) return u;
            return null;
        }
    }
}
