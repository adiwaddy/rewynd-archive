import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import '@fontsource/unbounded/500.css';
import '@fontsource/unbounded/600.css';
import '@fontsource/unbounded/700.css';
import '@fontsource/unbounded/800.css';
import '@fontsource/unbounded/900.css';
import '@fontsource/ibm-plex-mono/400.css';
import '@fontsource/ibm-plex-mono/500.css';
import '@fontsource-variable/manrope';
import './styles.css';
import AccessRoot from './components/AccessRoot';
import { loadRemoteSeasons } from './data/eras';

function boot() {
  // Public navigation never waits on optional remote season metadata.
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <AccessRoot />
    </StrictMode>,
  );
  void loadRemoteSeasons().then(() => {
    window.dispatchEvent(new Event('rewynd:seasons'));
  });
}

void boot();

// Offline-ready: cache the app shell after the first visit. The launcher loads
// the same bundle from its local vault, where this simply no-ops.
if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('./sw.js').catch(() => {
      /* offline mode is a bonus, never a blocker */
    });
  });
}
