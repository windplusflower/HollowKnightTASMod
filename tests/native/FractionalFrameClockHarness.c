/* Run the actual exported rate setter and PlayerLoop clock advance without
 * loading a DLL into the game. DllMain is never invoked by this executable. */
#include "../../native/HollowKnightTAS.ClockBridge/clock_bridge.c"
#include <stdio.h>

#define CHECK(value) do { if (!(value)) { fprintf(stderr, "FAIL line %d: %s\n", __LINE__, #value); return 1; } } while (0)

static void reset_clock(void)
{
    g_deterministic_clock_enabled = TRUE;
    g_deterministic_clock_frequency = 10000000;
    g_deterministic_clock_anchor.QuadPart = 0;
    g_v2_gate_enabled = TRUE;
    memset(&g_fractional_clock, 0, sizeof(g_fractional_clock));
    g_fractional_clock_configured = FALSE;
}

static int boundary_fault;
static int selected_numerator;
static int selected_denominator;
static LONGLONG time_update_anchor;
static int player_loop_entries;
static int time_update_entries;
static void __cdecl select_frame_rate(uint64_t completed)
{
    (void)completed;
    if (HktasClockBridge_SetFullRunFrameRateRatio(selected_numerator, selected_denominator) != 1)
        boundary_fault = 1;
    int before = time_update_entries;
    boot_time_update();
    boot_player_loop();
    if (time_update_entries != before || g_boot_frame_prepared)
        boundary_fault = 1;
}
static void __cdecl observe_time_update(void)
{
    ++time_update_entries;
    time_update_anchor = g_deterministic_clock_anchor.QuadPart;
}
static void __cdecl observe_player_loop(void)
{
    ++player_loop_entries;
    if (!g_boot_frame_prepared || time_update_anchor != g_deterministic_clock_anchor.QuadPart)
        boundary_fault = 1;
    boot_player_loop(); /* A nested window loop must not execute another frame. */
}

int main(void)
{
    reset_clock();
    /* Reconfiguration happens every real frame: it must never reset phase. */
    for (int i = 1; i <= 1000000; ++i) {
        CHECK(HktasClockBridge_SetFullRunFrameRateRatio(99999, 1000) == 1);
        int64_t before = g_deterministic_clock_anchor.QuadPart;
        int64_t step = HktasClockBridge_GetDeterministicClockStepTicks();
        advance_boot_frame_clock();
        CHECK(g_deterministic_clock_anchor.QuadPart - before == step);
        CHECK(HktasClockBridge_GetDeterministicClockStepTicks() == step);
        __int128 error = (__int128)i * 10000000 * 1000
            - (__int128)g_deterministic_clock_anchor.QuadPart * 99999;
        CHECK(error >= 0 && error <= 99999); /* at most one QPC tick */
    }
    printf("PASS 1000000 frames at 99.999 FPS; cumulative error <= 1 QPC tick\n");
    reset_clock();
    for (int i = 0; i < 100000; ++i) {
        CHECK(HktasClockBridge_SetFullRunFrameRateRatio(99999, 1000) == 1);
        advance_boot_frame_clock();
        CHECK(HktasClockBridge_SetFullRunFrameRateRatio(60001, 1000) == 1);
        advance_boot_frame_clock();
    }
    __int128 expected = (__int128)100000 * 10000000 * 1000 * (99999 + 60001);
    __int128 error = expected - (__int128)g_deterministic_clock_anchor.QuadPart * 99999 * 60001;
    CHECK(error >= 0 && error <= (__int128)99999 * 60001);
    printf("PASS 200000 alternating fractional frames; carry survives rate changes\n");
    int64_t anchor = g_deterministic_clock_anchor.QuadPart;
    uint64_t phase = g_fractional_clock.phase;
    for (int i = 0; i < 1000; ++i) {
        CHECK(HktasClockBridge_SetFullRunFrameRateRatio(99999, 1000) == 1);
        (void)HktasClockBridge_GetDeterministicClockStepTicks();
    }
    CHECK(g_deterministic_clock_anchor.QuadPart == anchor && g_fractional_clock.phase == phase);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(0, 1) == 0);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(1, 0) == 0);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(100000000001LL, 1000000) == 0);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(999999, 1000000) == 0);
    CHECK(HktasClockBridge_SetFullRunFrameRate(100001) == 0);
    CHECK(g_deterministic_clock_anchor.QuadPart == anchor && g_fractional_clock.phase == phase);
    printf("PASS paused queries/configuration and invalid ratios do not advance time\n");
    reset_clock();
    for (int fps = 1; fps <= 1000; ++fps) {
        CHECK(HktasClockBridge_SetFullRunFrameRate(fps) == 1);
        int64_t before = g_deterministic_clock_anchor.QuadPart;
        advance_boot_frame_clock();
        CHECK(g_deterministic_clock_anchor.QuadPart - before == (10000000 + fps / 2) / fps);
    }
    for (int fps = 1001; fps <= 100000; fps += 999) {
        CHECK(HktasClockBridge_SetFullRunFrameRate(fps) == 1);
        int64_t before = g_deterministic_clock_anchor.QuadPart;
        advance_boot_frame_clock();
        CHECK(g_deterministic_clock_anchor.QuadPart - before == (10000000 + fps / 2) / fps);
    }
    CHECK(HktasClockBridge_SetFullRunFrameRate(100000) == 1);
    {
        int64_t before = g_deterministic_clock_anchor.QuadPart;
        advance_boot_frame_clock();
        CHECK(g_deterministic_clock_anchor.QuadPart - before == 100);
    }
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(99999999999LL, 1000000) == 1);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(2147483648LL, 1000000) == 1);
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(1000001LL, 1000000) == 1);
    reset_clock();
    for (int i = 1; i <= 100000; ++i) {
        CHECK(HktasClockBridge_SetFullRunFrameRateRatio64(99999999999LL, 1000000) == 1);
        advance_boot_frame_clock();
        __int128 hi_error = (__int128)i * 10000000 * 1000000
            - (__int128)g_deterministic_clock_anchor.QuadPart * 99999999999LL;
        CHECK(hi_error >= 0 && hi_error <= 99999999999LL);
    }
    printf("PASS all legacy/high integer rates and 64-bit six-decimal boundaries (up to 100000 FPS)\n");
    /* Verify packed 64-bit ratio encoding/decoding preserves legacy 32-bit layout
     * and handles numerators > INT32_MAX up to 100000 * 1000000 canonically. */
    {
        int32_t pn = 0, pd = 0;
        int64_t un = 0;
        int32_t ud = 0;
        hktas_pack_rate_ratio(50, 1, &pn, &pd);
        CHECK(pn == 50 && pd == 1);
        CHECK(hktas_unpack_rate_ratio(pn, pd, &un, &ud) == 1 && un == 50 && ud == 1);
        hktas_pack_rate_ratio(100000, 1, &pn, &pd);
        CHECK(pn == 100000 && pd == 1);
        CHECK(hktas_unpack_rate_ratio(pn, pd, &un, &ud) == 1 && un == 100000 && ud == 1);
        hktas_pack_rate_ratio(2147483648LL, 1000000, &pn, &pd);
        CHECK(((uint32_t)pd & HKTAS_RATIO_PACK_FLAG) != 0u);
        CHECK(hktas_unpack_rate_ratio(pn, pd, &un, &ud) == 1 && un == 2147483648LL && ud == 1000000);
        hktas_pack_rate_ratio(99999999999LL, 1000000, &pn, &pd);
        CHECK(((uint32_t)pd & HKTAS_RATIO_PACK_FLAG) != 0u);
        CHECK(hktas_unpack_rate_ratio(pn, pd, &un, &ud) == 1 && un == 99999999999LL && ud == 1000000);
        CHECK(hktas_unpack_rate_ratio(50, (int32_t)(HKTAS_RATIO_PACK_FLAG | 1u), &un, &ud) == 0);
        CHECK(hktas_unpack_rate_ratio(100, -1, &un, &ud) == 0);
        CHECK(hktas_unpack_rate_ratio(0, 1, &un, &ud) == 0);
        CHECK(hktas_unpack_rate_ratio(50, 0, &un, &ud) == 0);
    }
    printf("PASS packed 64-bit ratio encoding/decoding preserves 1128B HTC1 / 1192B RFC1 compatibility\n");
    reset_clock();
    g_loading_startup_clock_enabled = TRUE;
    g_loading_startup_clock_frozen_frame = TRUE;
    CHECK(HktasClockBridge_SetFullRunFrameRateRatio(99999, 1000) == 1);
    advance_boot_frame_clock();
    CHECK(g_deterministic_clock_anchor.QuadPart == 0 && g_fractional_clock.phase == 0);
    g_loading_startup_clock_frozen_frame = FALSE;
    g_status = 2;
    g_query_performance_counter = QueryPerformanceCounter;
    g_virtual_clock_main_thread_id = GetCurrentThreadId();
    for (LONG i = 1; i <= 10000; ++i) {
        advance_boot_frame_clock();
        LONGLONG current = g_deterministic_clock_anchor.QuadPart;
        uint64_t current_phase = g_fractional_clock.phase;
        CHECK(HktasClockBridge_AdvanceDeterministicFrameClock(i) == 1);
        CHECK(g_deterministic_clock_anchor.QuadPart == current && g_fractional_clock.phase == current_phase);
        CHECK(HktasClockBridge_AdvanceDeterministicFrameClock(i) == -5);
    }
    printf("PASS canonical bootstrap holds time and managed observations never double-advance it\n");
    reset_clock();
    g_loading_startup_clock_enabled = FALSE;
    g_guard_armed = g_guard_install_status = 1;
    hktas_v2_state state = {0};
    state.magic = HKTAS_V2_MAGIC;
    state.version = HKTAS_V2_VERSION;
    memset(state.token, 'a', sizeof(state.token));
    SetEnvironmentVariableW(L"HKTAS_BOOT_GATE_TOKEN", L"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
    state.mode = HKTAS_V2_MODE_RUN;
    state.bootstrap_armed = 1;
    state.descriptor_sha256[0] = 1;
    g_v2_state = &state;
    g_v2_hash_latched = FALSE;
    g_v2_before_callback = select_frame_rate;
    g_boot_ready = CreateEventW(NULL, TRUE, FALSE, NULL);
    CHECK(g_boot_ready != NULL);
    g_boot_original_time_update = observe_time_update;
    g_boot_original_player_loop = observe_player_loop;
    const int numerators[] = {50, 100, 25, 99999, 50};
    const int denominators[] = {1, 1, 1, 1000, 1};
    for (int i = 0; i < 5; ++i) {
        selected_numerator = numerators[i];
        selected_denominator = denominators[i];
        LONGLONG before = g_deterministic_clock_anchor.QuadPart;
        boot_time_update();
        CHECK(!boundary_fault && g_boot_frame_prepared && g_boot_loop_active);
        CHECK(state.completed_frames == i);
        CHECK(time_update_entries == i + 1);
        CHECK(time_update_anchor - before == g_deterministic_clock_step_ticks);
        boot_player_loop();
        CHECK(!boundary_fault && !g_boot_frame_prepared && !g_boot_loop_active);
        CHECK(state.completed_frames == i + 1);
        CHECK(player_loop_entries == i + 1);
        CHECK(g_deterministic_clock_anchor.QuadPart == time_update_anchor);
    }
    CloseHandle(g_boot_ready);
    printf("PASS rate changes reach TimeUpdate before gameplay; each completed loop advances once\n");
    return 0;
}
