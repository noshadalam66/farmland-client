mergeInto(LibraryManager.library, {
  $FarmlandFirebaseProviders: {
    auth: null,
    result: null,
    busy: false,
    loadScript: function (url) {
      return new Promise(function (resolve, reject) {
        var script = document.createElement('script');
        script.src = url;
        script.onload = resolve;
        script.onerror = reject;
        document.head.appendChild(script);
      });
    }
  },
  FarmlandPrepareProviderAuth__deps: ['$FarmlandFirebaseProviders'],
  FarmlandPrepareProviderAuth: function (key, domain) {
    var state = FarmlandFirebaseProviders;
    var config = { apiKey: UTF8ToString(key), authDomain: UTF8ToString(domain) };
    var base = 'https://www.gstatic.com/firebasejs/10.14.1/';
    state.loadScript(base + 'firebase-app-compat.js').then(function () {
      return state.loadScript(base + 'firebase-auth-compat.js');
    }).then(function () {
      var app = firebase.initializeApp(config, 'farmland-provider');
      var auth = app.auth();
      return auth.setPersistence(firebase.auth.Auth.Persistence.NONE).then(function () {
        state.auth = auth;
      });
    }).catch(function () {
      state.auth = null;
    });
  },
  FarmlandStartProviderAuth__deps: ['$FarmlandFirebaseProviders'],
  FarmlandStartProviderAuth: function (providerId) {
    var state = FarmlandFirebaseProviders;
    if (state.busy || !state.auth) return 0;
    state.busy = true;
    state.result = null;
    var provider = UTF8ToString(providerId) === 'google.com'
      ? new firebase.auth.GoogleAuthProvider() : new firebase.auth.OAuthProvider('apple.com');
    state.auth.signInWithPopup(provider).then(function (credential) {
      return credential.user.getIdTokenResult().then(function (result) {
        return {
          idToken: result.token,
          refreshToken: credential.user.refreshToken,
          expiresIn: Math.floor((Date.parse(result.expirationTime) - Date.now()) / 1000)
        };
      });
    }).then(function (result) {
      return state.auth.signOut().then(function () { return result; });
    }).then(function (result) {
      state.result = result;
      state.busy = false;
    }).catch(function (error) {
      state.result = { error: error.code || 'auth/sign-in-failed' };
      state.busy = false;
    });
    return 1;
  },
  FarmlandReadProviderAuth__deps: ['$FarmlandFirebaseProviders'],
  FarmlandReadProviderAuth: function () {
    var state = FarmlandFirebaseProviders;
    if (!state.result) return 0;
    var data = JSON.stringify(state.result);
    state.result = null;
    var bytes = lengthBytesUTF8(data) + 1;
    var buffer = _malloc(bytes);
    stringToUTF8(data, buffer, bytes);
    return buffer;
  }
});
