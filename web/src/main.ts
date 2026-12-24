import '@fontsource-variable/golos-text';
import '@fontsource/sofia-sans-extra-condensed/900.css';
import '@fontsource/sofia-sans-extra-condensed/900-italic.css';
import './lib/safari12';
import './app.css';
import { mount } from 'svelte';
import App from './App.svelte';

// iOS applies :active on touch only when the page listens for touchstart.
document.addEventListener('touchstart', () => {}, { passive: true });

mount(App, { target: document.getElementById('app')! });
