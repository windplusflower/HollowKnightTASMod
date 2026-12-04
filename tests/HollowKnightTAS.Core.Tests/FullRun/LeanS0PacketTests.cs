using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HollowKnightTAS.Core.Inspector;
using HollowKnightTAS.Runtime.FullRun;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HollowKnightTAS.Core.Tests.FullRun
{
    [TestClass]
    public sealed class LeanS0PacketTests
    {
        [TestMethod]
        public void InfoTimingRoundTripsAndLegacyPacketRequiresReplay()
        {
            var packet = CreateSamplePacket();
            var legacy = LeanS0PacketCodec.Decode(LeanS0PacketCodec.Encode(packet));
            Assert.ThrowsExactly<InvalidDataException>(() => legacy.C12_ControlPlane.RequireInfoTiming());

            var timing = new LeanS0InfoTimingState
            {
                RealSeconds = 1234.567890123456789012345m,
                GameSeconds = 1111.333333333333333333333m,
                PreviousGameState = InfoGameState.EnteringLevel,
                LookingForTeleport = true,
                Error = "GT unavailable"
            };
            packet.C12_ControlPlane.InfoTiming = timing;
            var decoded = LeanS0PacketCodec.Decode(LeanS0PacketCodec.Encode(packet));
            var restored = decoded.C12_ControlPlane.RequireInfoTiming();
            Assert.AreEqual(timing.RealSeconds, restored.RealSeconds);
            Assert.AreEqual(timing.GameSeconds, restored.GameSeconds);
            Assert.AreEqual(timing.PreviousGameState, restored.PreviousGameState);
            Assert.AreEqual(timing.LookingForTeleport, restored.LookingForTeleport);
            Assert.AreEqual(timing.Error, restored.Error);

            timing.GameSeconds = timing.RealSeconds + 1;
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Encode(packet));
        }

        private static LeanS0Packet CreateSamplePacket()
        {
            return new LeanS0Packet
            {
                BoundaryOrdinal = 8,
                SourceSceneName = "GG_Crystal_Guardian_2",
                TargetSceneName = "GG_Lost_Kin",
                EntryGateName = "door_dreamEnter",
                RngSeed = 123456789,
                RngSha256 = new string('a', 64),
                CapturedAtUtc = "2026-11-14T07:00:00Z",
                GameManagerProfileId = 3,
                C1_PlayerDataJson = "{\"health\":9,\"geo\":420}",
                C2_SceneDataJson = "{\"persistentBoolItems\":[]}",
                C3_BossSequence = new LeanS0BossSequenceState
                {
                    IsInSequence = true,
                    WasCompleted = false,
                    BossIndex = 7,
                    LastSelectedButton = 2,
                    SequenceName = "Boss Sequence Tier 4",
                    HasCurrentData = true,
                    BindingsMask = 0,
                    Timer = 210.5f,
                    KnightDamaged = true,
                    PlayerDataKey = "bossDoorStateTier4",
                    PreviousCompletion = new LeanS0BossDoorCompletionDto
                    {
                        CanUnlock = true,
                        Unlocked = true,
                        Completed = false,
                        ViewedBossSceneCompletions = new List<string> { "GG_Enraged_Guardian" }
                    },
                    PreviousEquippedCharms = new[] { 13, 21, 25, 32 },
                    WasOvercharmed = false,
                    HasPendingSequenceSetup = true
                },
                C4_StaticVariables = new Dictionary<string, LeanS0TypedValue>
                {
                    ["currentBossDoorPD"] = new LeanS0TypedValue { Kind = "string", Value = "bossDoorStateTier4" },
                    ["firstBossScene"] = new LeanS0TypedValue { Kind = "string", Value = "GG_Crystal_Guardian_2" }
                },
                C5_PlayMakerGlobals = new LeanS0PlayMakerGlobalsState
                {
                    IsHudOut = false,
                    LowHealthFxWaitTime = 0.15f,
                    LowHealthFxActiveState = "Idle",
                    SlideOutActiveState = "Idle"
                },
                C6_TransitionInfo = new LeanS0TransitionInfo
                {
                    SceneName = "GG_Lost_Kin",
                    EntryGateName = "door_dreamEnter",
                    HeroLeaveDirection = null,
                    Visualization = 4,
                    EntryDelay = 0f,
                    AlwaysUnloadUnusedAssets = false,
                    PreventCameraFadeOut = false,
                    IsFirstLevelForPlayer = false
                },
                C7_HeroController = new LeanS0HeroControllerState
                {
                    FacingRight = true,
                    AttackCooldown = 0.12f,
                    HitsSinceShielded = 2,
                    WieldingLantern = false,
                    BlockerFix = true,
                    JumpedSteps = 12,
                    HurtboxHeight = 1.16978645f,
                    HurtboxOffsetY = -0.6942673f
                },
                C8_KnightFsms = new LeanS0KnightFsmsState
                {
                    SporeCooldownActiveState = "Idle",
                    SporeCooldownPreviousState = "Init",
                    DreamReturnActiveState = "Idle",
                    DreamReturnPreviousState = "Check",
                    DreamReturnBools = new Dictionary<string, bool> { ["Dream Returning"] = true, ["Gate Returning"] = false },
                    DreamReturnFloats = new Dictionary<string, float> { ["Gate X"] = 12.5f },
                    DreamReturnInts = new Dictionary<string, int> { ["Decrement"] = -1 },
                    DreamReturnVector2s = new Dictionary<string, float[]> { ["Respawn Pos"] = new[] { 10f, 20f } },
                    DreamReturnVector3s = new Dictionary<string, float[]>(),
                    ControlInterpolationActiveState = "Check Pause"
                },
                C9_CharmMinions = new LeanS0CharmMinionsState
                {
                    HatchlingCount = 2,
                    HatchlingDreamgateEntry = false,
                    Grimmchild = new LeanS0GrimmchildState
                    {
                        ActiveSelf = true,
                        LocalPosition = new[] { 1.25f, 3.5f, 0f },
                        LocalRotation = new[] { 0f, 0f, 0f, 1f },
                        LocalScale = new[] { -1f, 1f, 1f },
                        RbPosition = new[] { 1.25f, 3.5f },
                        RbVelocity = new[] { 0.4f, -0.2f },
                        BounceVelocity = new[] { 0.4f, -0.2f },
                        BounceLastPos = new[] { 1.2f, 3.55f },
                        BounceSpeed = 0.447f,
                        BounceStepCounter = 3,
                        Bouncing = false,
                        ControlActiveState = "Follow",
                        ControlPreviousState = "Pause",
                        Floats = new Dictionary<string, float> { ["Attack Timer"] = 0.55f },
                        Ints = new Dictionary<string, int> { ["Grimm Level"] = 4 },
                        Bools = new Dictionary<string, bool> { ["Away"] = false },
                        Strings = new Dictionary<string, string> { ["Fly Anim"] = "Fly" },
                        Vector3s = new Dictionary<string, float[]> { ["Offset"] = new[] { -1.2f, 0.8f, 0f } },
                        WaitTimer = 0f,
                        FlyTimer = 0.1f
                    }
                },
                C10_Input = new LeanS0InputContainer
                {
                    Input = new LeanS0InputStateDto
                    {
                        MovieFrame = 6706,
                        AuthoredEdges = new[] { 1 },
                        KeyboardPrevious = new short[] { 32 },
                        KeyboardCurrent = Array.Empty<short>()
                    },
                    Mouse = new LeanS0MouseStateDto
                    {
                        Width = 1920,
                        Height = 1080
                    }
                },
                C11_Time = new LeanS0TimeState { TimeScale = 1f, TimeSlowedCount = 0 },
                C12_ControlPlane = new LeanS0ControlPlaneState
                {
                    MovieId = "p3b-test",
                    MoviePrefixSha256 = new string('b', 64),
                    MovieFrame = 6706,
                    NativeFrame = 6975,
                    ConsumedSamples = 6706,
                    SkippedLoadingFrames = 269,
                    ActiveFrameRate = 60m,
                    RecordingFrameRate = 60m,
                    NativeClockBase64 = Convert.ToBase64String(new byte[16]),
                    ClockRandomBase64 = Convert.ToBase64String(new byte[16]),
                    ClockObserverBase64 = Convert.ToBase64String(new byte[16])
                },
                D3_MusicCue = new LeanS0AudioCueState { MusicCueName = "GG_Main", AtmosCueName = "GG_Atmos" }
            };
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesAllFields()
        {
            LeanS0Packet original = CreateSamplePacket();
            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            Assert.AreEqual(LeanS0PacketCodec.SchemaVersion, decoded.Schema);
            Assert.AreEqual(8, decoded.BoundaryOrdinal);
            Assert.AreEqual("GG_Crystal_Guardian_2", decoded.SourceSceneName);
            Assert.AreEqual("GG_Lost_Kin", decoded.TargetSceneName);
            Assert.AreEqual("door_dreamEnter", decoded.EntryGateName);
            Assert.AreEqual(123456789, decoded.RngSeed);
            Assert.AreEqual(3, decoded.GameManagerProfileId);
            Assert.AreEqual(original.C1_PlayerDataJson, decoded.C1_PlayerDataJson);
            Assert.AreEqual(original.C3_BossSequence.SequenceName, decoded.C3_BossSequence.SequenceName);
            Assert.IsTrue(decoded.C3_BossSequence.HasPendingSequenceSetup);
            Assert.AreEqual(12, decoded.C7_HeroController.JumpedSteps);
            Assert.AreEqual(1.16978645f, decoded.C7_HeroController.HurtboxHeight);
            Assert.AreEqual(-0.6942673f, decoded.C7_HeroController.HurtboxOffsetY);
            Assert.IsTrue(decoded.C8_KnightFsms.DreamReturnBools["Dream Returning"]);
            Assert.AreEqual(12.5f, decoded.C8_KnightFsms.DreamReturnFloats["Gate X"]);
            Assert.AreEqual(10f, decoded.C8_KnightFsms.DreamReturnVector2s["Respawn Pos"][0]);
            Assert.AreEqual(0.15f, decoded.C5_PlayMakerGlobals.LowHealthFxWaitTime);
            Assert.AreEqual("Idle", decoded.C5_PlayMakerGlobals.LowHealthFxActiveState);
            Assert.AreEqual("Idle", decoded.C5_PlayMakerGlobals.SlideOutActiveState);
            Assert.AreEqual("bossDoorStateTier4", decoded.C4_StaticVariables["currentBossDoorPD"].Value);
            Assert.AreEqual(2, decoded.C9_CharmMinions.HatchlingCount);
            Assert.IsNotNull(decoded.C9_CharmMinions.Grimmchild);
            Assert.AreEqual(0.55f, decoded.C9_CharmMinions.Grimmchild!.Floats["Attack Timer"]);
            Assert.AreEqual(6706, decoded.C12_ControlPlane.MovieFrame);
            Assert.AreEqual("GG_Main", decoded.D3_MusicCue.MusicCueName);
        }

        [TestMethod]
        public void DeserializeJson_RejectsUnknownField()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original);
            string mutatedJson = json.Substring(0, json.Length - 1) + ",\"UnexpectedField\":123}";

            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.DeserializeJson(mutatedJson));
        }

        [TestMethod]
        public void DeserializeJson_RejectsWrongSchemaVersion()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(LeanS0PacketCodec.SchemaVersion, "lean-s0-packet-v999");

            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.DeserializeJson(json));
        }

        [TestMethod]
        public void DeserializeJson_AcceptsLegacyV1PacketWithoutHurtboxState()
        {
            var legacy = Newtonsoft.Json.Linq.JObject.Parse(LeanS0PacketCodec.SerializeJson(CreateSamplePacket()));
            legacy[nameof(LeanS0Packet.Schema)] = LeanS0PacketCodec.LegacySchemaVersionV1;
            var hero = (Newtonsoft.Json.Linq.JObject)legacy[nameof(LeanS0Packet.C7_HeroController)]!;
            hero.Remove(nameof(LeanS0HeroControllerState.HurtboxHeight));
            hero.Remove(nameof(LeanS0HeroControllerState.HurtboxOffsetY));

            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(legacy.ToString());
            Assert.AreEqual(LeanS0PacketCodec.LegacySchemaVersionV1, decoded.Schema);
            Assert.IsNull(decoded.C7_HeroController.HurtboxHeight);
            Assert.IsNull(decoded.C7_HeroController.HurtboxOffsetY);
        }

        [TestMethod]
        public void DeserializeJson_RejectsV2PacketWithoutHurtboxState()
        {
            var v2 = Newtonsoft.Json.Linq.JObject.Parse(LeanS0PacketCodec.SerializeJson(CreateSamplePacket()));
            var hero = (Newtonsoft.Json.Linq.JObject)v2[nameof(LeanS0Packet.C7_HeroController)]!;
            hero.Remove(nameof(LeanS0HeroControllerState.HurtboxHeight));
            hero.Remove(nameof(LeanS0HeroControllerState.HurtboxOffsetY));

            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.DeserializeJson(v2.ToString()));
        }

        [TestMethod]
        [DataRow(null, -0.703125f)]
        [DataRow(1.1875f, null)]
        [DataRow(-1f, 0f)]
        [DataRow(float.NaN, 0f)]
        [DataRow(1.1875f, float.PositiveInfinity)]
        public void Validate_RejectsMissingOrInvalidHurtboxState(float? height, float? offsetY)
        {
            var packet = CreateSamplePacket();
            packet.C7_HeroController.HurtboxHeight = height;
            packet.C7_HeroController.HurtboxOffsetY = offsetY;

            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(packet));
        }

        [TestMethod]
        public void Decode_RejectsCorruptedChecksum()
        {
            byte[] encoded = LeanS0PacketCodec.Encode(CreateSamplePacket());
            encoded[encoded.Length - 1] ^= 0x5A;

            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Decode(encoded));
        }

        [TestMethod]
        public void DeserializeJson_DefaultsMissingGameManagerProfileIdToZero()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace("\"GameManagerProfileId\":3,", string.Empty, StringComparison.Ordinal);

            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.AreEqual(0, decoded.GameManagerProfileId);
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesC14ModRandom()
        {
            LeanS0Packet original = CreateSamplePacket();
            var seedArray = new int[56];
            for (int i = 0; i < seedArray.Length; i++)
            {
                seedArray[i] = (i * 131) + 17;
            }

            original.C14_ModRandom = new LeanS0ModRandomState
            {
                Ordinals = new Dictionary<string, uint>(StringComparer.Ordinal)
                {
                    ["PaleCourt:BossA:Update:12"] = 2,
                    ["HuKing:Controller:Awake:4"] = 1
                },
                Instances = new[]
                {
                    new LeanS0ModRandomInstanceState
                    {
                        CallsiteKey = "PaleCourt:BossA:Update:12",
                        Ordinal = 0,
                        Inext = 14,
                        Inextp = 35,
                        SeedArray = seedArray
                    }
                }
            };

            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            Assert.IsNotNull(decoded.C14_ModRandom);
            Assert.AreEqual(2, decoded.C14_ModRandom!.Ordinals.Count);
            Assert.AreEqual(2u, decoded.C14_ModRandom.Ordinals["PaleCourt:BossA:Update:12"]);
            Assert.AreEqual(1u, decoded.C14_ModRandom.Ordinals["HuKing:Controller:Awake:4"]);
            Assert.AreEqual(1, decoded.C14_ModRandom.Instances.Length);
            Assert.AreEqual("PaleCourt:BossA:Update:12", decoded.C14_ModRandom.Instances[0].CallsiteKey);
            Assert.AreEqual(0u, decoded.C14_ModRandom.Instances[0].Ordinal);
            Assert.AreEqual(14, decoded.C14_ModRandom.Instances[0].Inext);
            Assert.AreEqual(35, decoded.C14_ModRandom.Instances[0].Inextp);
            CollectionAssert.AreEqual(seedArray, decoded.C14_ModRandom.Instances[0].SeedArray);
        }

        [TestMethod]
        public void Validate_RejectsInvalidC14ModRandom()
        {
            LeanS0Packet badSeedLen = CreateSamplePacket();
            badSeedLen.C14_ModRandom = new LeanS0ModRandomState
            {
                Ordinals = new Dictionary<string, uint> { ["Mod:Type:Method:0"] = 1 },
                Instances = new[]
                {
                    new LeanS0ModRandomInstanceState
                    {
                        CallsiteKey = "Mod:Type:Method:0",
                        Ordinal = 0,
                        Inext = 1,
                        Inextp = 22,
                        SeedArray = new int[55]
                    }
                }
            };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badSeedLen));

            LeanS0Packet badInext = CreateSamplePacket();
            badInext.C14_ModRandom = new LeanS0ModRandomState
            {
                Ordinals = new Dictionary<string, uint> { ["Mod:Type:Method:0"] = 1 },
                Instances = new[]
                {
                    new LeanS0ModRandomInstanceState
                    {
                        CallsiteKey = "Mod:Type:Method:0",
                        Ordinal = 0,
                        Inext = 56,
                        Inextp = 22,
                        SeedArray = new int[56]
                    }
                }
            };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badInext));

            LeanS0Packet badInextp = CreateSamplePacket();
            badInextp.C14_ModRandom = new LeanS0ModRandomState
            {
                Ordinals = new Dictionary<string, uint> { ["Mod:Type:Method:0"] = 1 },
                Instances = new[]
                {
                    new LeanS0ModRandomInstanceState
                    {
                        CallsiteKey = "Mod:Type:Method:0",
                        Ordinal = 0,
                        Inext = 10,
                        Inextp = -1,
                        SeedArray = new int[56]
                    }
                }
            };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badInextp));
        }

        [TestMethod]
        public void DeserializeJson_LegacyPacketWithoutC14ModRandom_RemainsCompatible()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(",\"C14_ModRandom\":null", string.Empty, StringComparison.Ordinal);

            Assert.IsFalse(json.Contains("C14_ModRandom", StringComparison.Ordinal));
            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.IsNull(decoded.C14_ModRandom);
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesPendingBossStatueSetup()
        {
            LeanS0Packet original = CreateSamplePacket();
            original.C3_BossSequence = new LeanS0BossSequenceState
            {
                IsInSequence = false,
                WasCompleted = false,
                BossIndex = -1,
                LastSelectedButton = 1,
                SequenceName = string.Empty,
                HasCurrentData = false,
                HasPendingSetup = true,
                PendingLevel = 1,
                PendingStatueSceneName = "GG_Ghost_Marmu",
                PendingStatueStatePd = "statueStateMarmu",
                PendingDreamStatueStatePd = string.Empty,
                PendingStatueIsAlwaysUnlocked = true,
                HasPendingCompletionCache = true,
                HasPendingSequenceSetup = false
            };

            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            Assert.IsFalse(decoded.C3_BossSequence.HasCurrentData);
            Assert.IsTrue(decoded.C3_BossSequence.HasPendingSetup);
            Assert.AreEqual(1, decoded.C3_BossSequence.PendingLevel);
            Assert.AreEqual("GG_Ghost_Marmu", decoded.C3_BossSequence.PendingStatueSceneName);
            Assert.AreEqual("statueStateMarmu", decoded.C3_BossSequence.PendingStatueStatePd);
            Assert.IsTrue(decoded.C3_BossSequence.PendingStatueIsAlwaysUnlocked);
            Assert.IsTrue(decoded.C3_BossSequence.HasPendingCompletionCache);
            Assert.IsFalse(decoded.C3_BossSequence.HasPendingSequenceSetup);
        }

        [TestMethod]
        public void DeserializeJson_LegacyPacketWithoutPendingStatueIsAlwaysUnlocked_RemainsCompatible()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(",\"PendingStatueIsAlwaysUnlocked\":false", string.Empty, StringComparison.Ordinal);

            Assert.IsFalse(json.Contains("PendingStatueIsAlwaysUnlocked", StringComparison.Ordinal));
            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.IsFalse(decoded.C3_BossSequence.PendingStatueIsAlwaysUnlocked);
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesHeroSpatialPositionAndVelocity()
        {
            LeanS0Packet original = CreateSamplePacket();
            original.C7_HeroController.Position = new[] { 189.17f, 63.41f, 0.004f };
            original.C7_HeroController.RbPosition = new[] { 189.17f, 63.41f };
            original.C7_HeroController.RbVelocity = new[] { 8.3f, -1.5f };

            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            CollectionAssert.AreEqual(new[] { 189.17f, 63.41f, 0.004f }, decoded.C7_HeroController.Position);
            CollectionAssert.AreEqual(new[] { 189.17f, 63.41f }, decoded.C7_HeroController.RbPosition);
            CollectionAssert.AreEqual(new[] { 8.3f, -1.5f }, decoded.C7_HeroController.RbVelocity);
        }

        [TestMethod]
        public void Validate_RejectsInvalidHeroSpatialArrayLengths()
        {
            LeanS0Packet badPos = CreateSamplePacket();
            badPos.C7_HeroController.Position = new[] { 1f, 2f };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badPos));

            LeanS0Packet badRbPos = CreateSamplePacket();
            badRbPos.C7_HeroController.RbPosition = new[] { 1f, 2f, 3f };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badRbPos));

            LeanS0Packet badRbVel = CreateSamplePacket();
            badRbVel.C7_HeroController.RbVelocity = new[] { 1f };
            Assert.ThrowsExactly<InvalidDataException>(() => LeanS0PacketCodec.Validate(badRbVel));
        }

        [TestMethod]
        public void DeserializeJson_LegacyPacketWithoutHeroSpatialFields_RemainsCompatible()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(",\"Position\":null,\"RbPosition\":null,\"RbVelocity\":null", string.Empty, StringComparison.Ordinal);

            Assert.IsFalse(json.Contains("\"Position\"", StringComparison.Ordinal));
            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.IsNull(decoded.C7_HeroController.Position);
            Assert.IsNull(decoded.C7_HeroController.RbPosition);
            Assert.IsNull(decoded.C7_HeroController.RbVelocity);
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesCrossSceneCharmTimers()
        {
            LeanS0Packet original = CreateSamplePacket();
            original.C8_KnightFsms.SporeCooldownWaitTimer = 1.75f;
            original.C8_KnightFsms.SpellControlSporeCooldown = true;
            original.C9_CharmMinions.WhiteCharmActiveState = "Wait";
            original.C9_CharmMinions.WhiteCharmWaitTimer = 0.85f;

            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            Assert.AreEqual(1.75f, decoded.C8_KnightFsms.SporeCooldownWaitTimer);
            Assert.AreEqual(true, decoded.C8_KnightFsms.SpellControlSporeCooldown);
            Assert.AreEqual("Wait", decoded.C9_CharmMinions.WhiteCharmActiveState);
            Assert.AreEqual(0.85f, decoded.C9_CharmMinions.WhiteCharmWaitTimer);
        }

        [TestMethod]
        public void DeserializeJson_LegacyPacketWithoutCrossSceneCharmTimers_RemainsCompatible()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(",\"SporeCooldownWaitTimer\":null,\"SpellControlSporeCooldown\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"WhiteCharmActiveState\":null,\"WhiteCharmWaitTimer\":null", string.Empty, StringComparison.Ordinal);

            Assert.IsFalse(json.Contains("SporeCooldownWaitTimer", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("WhiteCharmActiveState", StringComparison.Ordinal));

            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.IsNull(decoded.C8_KnightFsms.SporeCooldownWaitTimer);
            Assert.IsNull(decoded.C8_KnightFsms.SpellControlSporeCooldown);
            Assert.IsNull(decoded.C9_CharmMinions.WhiteCharmActiveState);
            Assert.IsNull(decoded.C9_CharmMinions.WhiteCharmWaitTimer);
        }

        [TestMethod]
        public void EncodeDecode_RoundTrip_PreservesBossSequenceAliasingAndBossStatueLoadScenes()
        {
            LeanS0Packet original = CreateSamplePacket();
            original.C3_BossSequence.Timer = 132.031387f;
            original.C3_BossSequence.HasPreviousEquippedCharms = false;
            original.C3_BossSequence.PlayerDataAliasesCurrentData = true;
            original.C3_BossSequence.PlayerDataHasPreviousEquippedCharms = false;
            original.C3_BossSequence.StatueLoadCurrentBossSceneName = "GG_Hornet_1";
            original.C3_BossSequence.StatueLoadPreviousBossSceneName = "GG_Gruz_Mother";

            byte[] encoded = LeanS0PacketCodec.Encode(original);
            LeanS0Packet decoded = LeanS0PacketCodec.Decode(encoded);

            Assert.AreEqual(132.031387f, decoded.C3_BossSequence.Timer);
            Assert.AreEqual(false, decoded.C3_BossSequence.HasPreviousEquippedCharms);
            Assert.AreEqual(true, decoded.C3_BossSequence.PlayerDataAliasesCurrentData);
            Assert.AreEqual(false, decoded.C3_BossSequence.PlayerDataHasPreviousEquippedCharms);
            Assert.AreEqual("GG_Hornet_1", decoded.C3_BossSequence.StatueLoadCurrentBossSceneName);
            Assert.AreEqual("GG_Gruz_Mother", decoded.C3_BossSequence.StatueLoadPreviousBossSceneName);
        }

        [TestMethod]
        public void DeserializeJson_LegacyPacketWithoutBossStatueLoadAndAliasingFields_RemainsCompatible()
        {
            LeanS0Packet original = CreateSamplePacket();
            string json = LeanS0PacketCodec.SerializeJson(original)
                .Replace(",\"HasPreviousEquippedCharms\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"PlayerDataAliasesCurrentData\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"PlayerDataHasPreviousEquippedCharms\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"StatueLoadCurrentBossSceneName\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"StatueLoadPreviousBossSceneName\":null", string.Empty, StringComparison.Ordinal);

            Assert.IsFalse(json.Contains("HasPreviousEquippedCharms", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("PlayerDataAliasesCurrentData", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("PlayerDataHasPreviousEquippedCharms", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("StatueLoadCurrentBossSceneName", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("StatueLoadPreviousBossSceneName", StringComparison.Ordinal));

            LeanS0Packet decoded = LeanS0PacketCodec.DeserializeJson(json);
            Assert.AreEqual(210.5f, decoded.C3_BossSequence.Timer);
            Assert.IsNull(decoded.C3_BossSequence.HasPreviousEquippedCharms);
            Assert.IsNull(decoded.C3_BossSequence.PlayerDataAliasesCurrentData);
            Assert.IsNull(decoded.C3_BossSequence.PlayerDataHasPreviousEquippedCharms);
            Assert.IsNull(decoded.C3_BossSequence.StatueLoadCurrentBossSceneName);
            Assert.IsNull(decoded.C3_BossSequence.StatueLoadPreviousBossSceneName);
        }
    }
}
