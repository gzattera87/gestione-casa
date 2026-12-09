export const environment = {
  production: true,
  // URL del servizio Cloud Run (europe-west1).
  apiUrl: 'https://casa-api-665297415089.europe-west1.run.app',
  firebase: {
    apiKey: 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg',
    authDomain: 'gestione-casa-69336.firebaseapp.com',
    projectId: 'gestione-casa-69336',
    storageBucket: 'gestione-casa-69336.firebasestorage.app',
    messagingSenderId: '74594314757',
    appId: '1:74594314757:web:81f6097fb67095519f4a6c',
  },
  // Chiave pubblica Web Push (VAPID) di Firebase Cloud Messaging: console Firebase →
  // Impostazioni progetto → Cloud Messaging → Certificati push web. Vuota = notifiche non disponibili.
  vapidKey: '',
};
