import type { EnvironmentProviders, Provider } from '@angular/core';
import { inject, provideEnvironmentInitializer } from '@angular/core';
import { provideSession } from './session';
import type { SessionSettings } from './session-settings';
import type { SessionState } from './session-store';
import { SessionStore } from './session-store';

/** Provides the session with a state that no request found. Internal: `provideFakeSession` calls it from the testing entry point. */
export function ɵprovideKnownSession(state: SessionState, settings: SessionSettings): (Provider | EnvironmentProviders)[] {
    return [
        provideSession({ ...settings, loadOnStart: false }),
        provideEnvironmentInitializer(() => {
            inject(SessionStore).change(state);
        }),
    ];
}
