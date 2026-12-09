import type { Observable } from 'rxjs';
import { firstValueFrom, isObservable } from 'rxjs';

/** A call to the app's own sign-in, made through the app's client service, as a promise or an observable. */
export type SignInCall<T> = () => Promise<T> | Observable<T>;

/** Runs `call`, taking an observable's first value. */
export function settle<T>(call: SignInCall<T>): Promise<T> {
    // Called inside a promise, so a call that throws at once rejects rather than throwing.
    return Promise.resolve().then(() => {
        const answer = call();
        return isObservable(answer) ? firstValueFrom(answer) : answer;
    });
}
