// Textele aplicației, pe limbi (src/locales/<limba>.json), prin i18next. Deocamdată doar româna;
// o limbă nouă e încă un fișier, cu aceleași chei, în resources.
import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import ro from './locales/ro.json'

void i18n.use(initReactI18next).init({
  resources: { ro: { translation: ro } },
  lng: 'ro',
  fallbackLng: 'ro',
  // React scapă deja textele
  interpolation: { escapeValue: false },
})

// cheile din t('...') se verifică la compilare, după limba română
declare module 'i18next' {
  interface CustomTypeOptions {
    resources: { translation: typeof ro }
  }
}
