import { TestBed } from '@angular/core/testing';
import type { EnvironmentProviders } from '@angular/core';
import { LOCALE_ID } from '@angular/core';
import * as fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { AgoPipe, provideRelativeTime } from './ago.pipe';
import { relativeTime } from './relative-time';

const NOW = Date.UTC(2026, 11, 3, 9, 30);
const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

describe('relativeTime', () => {
    it.each([
        [NOW - 30 * SECOND, 'now'],
        [NOW - 12 * MINUTE, '12 minutes ago'],
        [NOW - 3 * HOUR - 59 * MINUTE, '3 hours ago'],
        [NOW - DAY, 'yesterday'],
        [NOW + 2 * DAY, 'in 2 days'],
        [NOW - 400 * DAY, 'last year'],
    ])('words %i in English as "%s"', (time, expected) => {
        expect(relativeTime(time, NOW, 'en')).toBe(expected);
    });

    it('words it in the locale given', () => {
        expect(relativeTime(NOW - 12 * MINUTE, NOW, 'de')).toBe('vor 12 Minuten');
    });

    it('is "now" for any time within a minute either way', async () => {
        await fc.assert(
            fc.property(fc.integer({ min: -MINUTE + 1, max: MINUTE - 1 }), (offset) => {
                expect(relativeTime(NOW + offset, NOW, 'en')).toBe('now');
            }),
            { numRuns: 200 },
        );
    });

    it('says a number and stops at the largest unit when asked', () => {
        const options = { numeric: 'always', largestUnit: 'day' } as const;

        expect(relativeTime(NOW - DAY, NOW, 'en', options)).toBe('1 day ago');
        expect(relativeTime(NOW - 400 * DAY, NOW, 'en', options)).toBe('400 days ago');
    });

    it('rounds when asked, as for an estimate', () => {
        expect(relativeTime(NOW + 50 * MINUTE, NOW, 'en', { rounding: 'round' })).toBe('in 1 hour');
        expect(relativeTime(NOW + 59.6 * MINUTE, NOW, 'en', { rounding: 'round' })).toBe('in 1 hour');
        expect(relativeTime(NOW - 50 * MINUTE, NOW, 'en', { rounding: 'round' })).toBe('1 hour ago');
        expect(relativeTime(NOW + 29 * MINUTE, NOW, 'en', { rounding: 'round' })).toBe('in 29 minutes');
        expect(relativeTime(NOW + 90 * MINUTE, NOW, 'en', { rounding: 'round' })).toBe('in 2 hours');
        expect(relativeTime(NOW + 50 * MINUTE, NOW, 'en', { rounding: 'round', largestUnit: 'minute' })).toBe('in 50 minutes');
    });

    it('words a time on the side not asked for as now', () => {
        expect(relativeTime(NOW + 3 * HOUR, NOW, 'en', { direction: 'past', now: 'just now' })).toBe('just now');
        expect(relativeTime(NOW - 3 * HOUR, NOW, 'en', { direction: 'future' })).toBe('now');
        expect(relativeTime(NOW + 3 * HOUR, NOW, 'en', { direction: 'future' })).toBe('in 3 hours');
    });

    it('says the words given for now even when always numeric', () => {
        expect(relativeTime(NOW - 30 * SECOND, NOW, 'en', { numeric: 'always' })).toBe('now');
        expect(relativeTime(NOW - 30 * SECOND, NOW, 'en', { now: 'just now' })).toBe('just now');
    });

    it('words the count in the app’s own words when given', () => {
        const words = (count: number, unit: string): string => `${String(count)} ${unit}`;

        expect(relativeTime(NOW + 3 * HOUR, NOW, 'en', { words })).toBe('3 hour');
        expect(relativeTime(NOW - 12 * MINUTE, NOW, 'en', { words })).toBe('-12 minute');
    });

    it.each([null, undefined, 'not a time', Number.NaN])('says the words for a missing time for %s', (time) => {
        expect(relativeTime(time, NOW, 'en', { missing: 'never' })).toBe('never');
        expect(relativeTime(time, NOW, 'en')).toBe('');
    });

    it('never words a past time as future when only the past is asked for', async () => {
        await fc.assert(
            fc.property(fc.integer({ min: -1000 * DAY, max: 1000 * DAY }), (offset) => {
                const words = relativeTime(NOW + offset, NOW, 'en', { direction: 'past', numeric: 'always' });
                expect(words.startsWith('in ')).toBe(false);
            }),
            { numRuns: 200 },
        );
    });
});

describe('AgoPipe', () => {
    function pipe(...providers: EnvironmentProviders[]): AgoPipe {
        TestBed.configureTestingModule({ providers: [{ provide: LOCALE_ID, useValue: 'en' }, ...providers] });
        return TestBed.runInInjectionContext(() => new AgoPipe());
    }

    it('words a time the server sent', () => {
        expect(pipe().transform(new Date(NOW - 3 * HOUR).toISOString(), NOW)).toBe('3 hours ago');
    });

    it.each([null, undefined, 'not a time'])('is empty for %s', (time) => {
        expect(pipe().transform(time, NOW)).toBe('');
    });

    it('starts from the app’s options, which its own override', () => {
        const ago = pipe(provideRelativeTime({ numeric: 'always', missing: 'never' }));

        expect(ago.transform(NOW - DAY, NOW)).toBe('1 day ago');
        expect(ago.transform(null, NOW)).toBe('never');
        expect(ago.transform(null, NOW, { missing: 'unknown' })).toBe('unknown');
    });
});
