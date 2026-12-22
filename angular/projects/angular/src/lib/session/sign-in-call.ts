import type { Observable } from 'rxjs';
import { firstValueFrom, isObservable } from 'rxjs';

/** Represents a call to the app's own sign-in that returns a promise or an observable. */
export type SignInCall<T> = () => Promise<T> | Observable<T>;

/** Runs `call` and returns a promise of its result, or of an observable's first value. */
export function settle<T>(call: SignInCall<T>): Promise<T> {
    // Calling it in a promise turns a synchronous throw into a rejection.
    return Promise.resolve().then(() => {
        const answer = call();
        return isObservable(answer) ? firstValueFrom(answer) : answer;
    });
}
