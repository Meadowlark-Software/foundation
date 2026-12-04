import { TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { AgoPipe } from './ago.pipe';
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

    it('is "now" for any time within a minute either way', () => {
        fc.assert(
            fc.property(fc.integer({ min: -MINUTE + 1, max: MINUTE - 1 }), (offset) => {
                expect(relativeTime(NOW + offset, NOW, 'en')).toBe('now');
            }),
            { numRuns: 200 },
        );
    });
});

describe('AgoPipe', () => {
    function pipe(): AgoPipe {
        TestBed.configureTestingModule({ providers: [{ provide: LOCALE_ID, useValue: 'en' }] });
        return TestBed.runInInjectionContext(() => new AgoPipe());
    }

    it('words a time the server sent', () => {
        expect(pipe().transform(new Date(NOW - 3 * HOUR).toISOString(), NOW)).toBe('3 hours ago');
    });

    it.each([null, undefined, 'not a time'])('is empty for %s', (time) => {
        expect(pipe().transform(time, NOW)).toBe('');
    });
});
