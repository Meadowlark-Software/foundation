import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { COPY_SHOWN_MS, clipboardCopy } from './clipboard-copy';

const LINK = 'https://shop.example/orders/17';

describe('clipboardCopy', () => {
    const writeText = vi.fn<(text: string) => Promise<void>>();

    beforeEach(() => {
        vi.useFakeTimers();
        writeText.mockResolvedValue(undefined);
        vi.stubGlobal('navigator', { clipboard: { writeText } });
    });

    afterEach(() => {
        vi.useRealTimers();
        vi.unstubAllGlobals();
        writeText.mockReset();
    });

    it('copies the text, and says so for a moment', async () => {
        const link = TestBed.runInInjectionContext(() => clipboardCopy());
        expect(link.outcome()).toBeNull();

        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(0);
        expect(writeText).toHaveBeenCalledExactlyOnceWith(LINK);
        expect(link.outcome()).toBe('copied');

        await vi.advanceTimersByTimeAsync(COPY_SHOWN_MS);
        expect(link.outcome()).toBeNull();
    });

    it('fails when the browser refuses', async () => {
        writeText.mockRejectedValue(new DOMException('Write permission denied.', 'NotAllowedError'));
        const link = TestBed.runInInjectionContext(() => clipboardCopy());

        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(0);

        expect(link.outcome()).toBe('failed');
    });

    it('fails when the page has no clipboard, and copies when asked again with one', async () => {
        vi.stubGlobal('navigator', {});
        const link = TestBed.runInInjectionContext(() => clipboardCopy());

        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(0);
        expect(link.outcome()).toBe('failed');

        vi.stubGlobal('navigator', { clipboard: { writeText } });
        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(0);
        expect(link.outcome()).toBe('copied');
    });

    it('holds the outcome of a second copy for its whole time', async () => {
        const link = TestBed.runInInjectionContext(() => clipboardCopy());
        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(COPY_SHOWN_MS - 1);

        link.copy(LINK);
        await vi.advanceTimersByTimeAsync(COPY_SHOWN_MS - 1);

        expect(link.outcome()).toBe('copied');
    });
});
