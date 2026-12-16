#ifndef HKTAS_FRACTIONAL_FRAME_CLOCK_H
#define HKTAS_FRACTIONAL_FRAME_CLOCK_H
#include <stdint.h>
#include <limits.h>

#define HKTAS_MAX_FPS 100000LL
#define HKTAS_MAX_FPS_DENOMINATOR 1000000
#define HKTAS_MAX_FPS_NUMERATOR (HKTAS_MAX_FPS * HKTAS_MAX_FPS_DENOMINATOR)
#define HKTAS_RATIO_PACK_FLAG 0x80000000u
#define HKTAS_RATIO_DENOM_MASK 0x000FFFFFu
#define HKTAS_RATIO_HIGH_SHIFT 20u

typedef struct hktas_fractional_clock {
    int64_t whole;
    uint64_t fraction;
    uint64_t phase;
} hktas_fractional_clock;

/* A common 64-bit fractional-tick phase survives rate changes and pauses.
 * Conversion truncates by less than 2^-64 QPC ticks per frame. Four 16-bit
 * divisions avoid compiler-specific 128-bit arithmetic while remaining exact
 * for numerators up to 10^11 (< 2^48). Integers deliberately retain the legacy
 * nearest-tick step for existing movies. */
static int hktas_fractional_configure(hktas_fractional_clock *clock,
    int64_t frequency, int64_t numerator, int32_t denominator)
{
    if (frequency <= 0 || numerator <= 0 || numerator > HKTAS_MAX_FPS_NUMERATOR
        || denominator <= 0 || denominator > HKTAS_MAX_FPS_DENOMINATOR
        || numerator < (int64_t)denominator || numerator > HKTAS_MAX_FPS * (int64_t)denominator
        || frequency > (INT64_MAX - numerator) / denominator) return 0;
    int64_t scaled = frequency * denominator;
    int64_t whole = scaled / numerator;
    uint64_t fraction = 0;
    if (numerator % denominator == 0) {
        int64_t fps = numerator / denominator;
        whole = (frequency + fps / 2) / fps;
    } else {
        uint64_t remainder = (uint64_t)(scaled % numerator);
        uint64_t denom = (uint64_t)numerator;
        uint64_t accum = 0;
        for (int step = 0; step < 4; ++step) {
            remainder <<= 16;
            accum = (accum << 16) | (remainder / denom);
            remainder %= denom;
        }
        fraction = accum;
    }
    if (whole <= 0) return 0;
    clock->whole = whole;
    clock->fraction = fraction;
    return 1;
}

/* Preserve the pinned 1128B HTC1 / 1192B RFC1 binary layouts: ratios whose
 * numerator fits in int32_t keep their exact legacy bit pattern; wider ratios
 * (up to 10^11, 37 bits) store the upper bits in the unused high bits of the
 * 32-bit denominator slot with bit 31 set. */
static void hktas_pack_rate_ratio(int64_t numerator, int32_t denominator,
    int32_t *out_numerator, int32_t *out_denominator)
{
    if (numerator <= INT32_MAX) {
        *out_numerator = (int32_t)numerator;
        *out_denominator = denominator;
    } else {
        uint64_t unum = (uint64_t)numerator;
        uint32_t high = (uint32_t)(unum >> 32);
        *out_numerator = (int32_t)(uint32_t)(unum & 0xFFFFFFFFu);
        *out_denominator = (int32_t)(HKTAS_RATIO_PACK_FLAG
            | (high << HKTAS_RATIO_HIGH_SHIFT)
            | ((uint32_t)denominator & HKTAS_RATIO_DENOM_MASK));
    }
}

static int hktas_unpack_rate_ratio(int32_t packed_numerator, int32_t packed_denominator,
    int64_t *out_numerator, int32_t *out_denominator)
{
    uint32_t raw_denom = (uint32_t)packed_denominator;
    if ((raw_denom & HKTAS_RATIO_PACK_FLAG) == 0u) {
        if (packed_numerator <= 0 || packed_denominator <= 0
            || packed_denominator > HKTAS_MAX_FPS_DENOMINATOR) return 0;
        *out_numerator = (int64_t)packed_numerator;
        *out_denominator = packed_denominator;
        return 1;
    }
    uint32_t denom = raw_denom & HKTAS_RATIO_DENOM_MASK;
    uint64_t high = (uint64_t)((raw_denom & ~HKTAS_RATIO_PACK_FLAG) >> HKTAS_RATIO_HIGH_SHIFT);
    uint64_t unum = (high << 32) | (uint32_t)packed_numerator;
    if (denom == 0u || denom > (uint32_t)HKTAS_MAX_FPS_DENOMINATOR
        || unum <= (uint64_t)INT32_MAX || unum > (uint64_t)HKTAS_MAX_FPS_NUMERATOR) return 0;
    *out_numerator = (int64_t)unum;
    *out_denominator = (int32_t)denom;
    return 1;
}

static int64_t hktas_fractional_peek(const hktas_fractional_clock *clock)
{
    return clock->whole + (clock->phase + clock->fraction < clock->phase ? 1 : 0);
}

static void hktas_fractional_consume(hktas_fractional_clock *clock)
{
    clock->phase += clock->fraction;
}
#endif
