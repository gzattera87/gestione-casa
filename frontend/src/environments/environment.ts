// Configurazione di sviluppo. In produzione `ng build` la sostituisce con environment.prod.ts.
export const environment = {
  production: false,
  apiUrl: 'http://localhost:5236',
  // Dalla console Firebase: Impostazioni progetto → Le tue app → Configurazione SDK.
  firebase: {
    apiKey: 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg',
    authDomain: 'gestione-casa-69336.firebaseapp.com',
    projectId: 'gestione-casa-69336',
    storageBucket: 'gestione-casa-69336.firebasestorage.app',
    messagingSenderId: '74594314757',
    appId: '1:74594314757:web:81f6097fb67095519f4a6c',
  },
  // Chiave pubblica Web Push (VAPID): vedi environment.prod.ts. Vuota = notifiche non disponibili.
  vapidKey: '',
};
