// Browser helpers the app's components call through JS interop.
window.pickaname = (function () {
    // Plan A10: the id of the session this browser's host screen last showed. It decides nothing
    // about who is host (the HttpOnly cookie does); the home page uses it only to tell a returning host
    // that their session ended (CAP-03-WARN-04, UC-02 2.alt.1). localStorage can be blocked; then
    // nothing is remembered and nothing breaks.
    const key = 'pickaname.hostedSession';

    function attempt(action, fallback) {
        try {
            return action();
        } catch {
            return fallback;
        }
    }

    return {
        hostedSession: {
            get: () => attempt(() => localStorage.getItem(key), null),
            set: (id) => attempt(() => localStorage.setItem(key, id)),
            clear: () => attempt(() => localStorage.removeItem(key)),
            // Forget it only if it still names this session; another tab may have stored a newer one.
            clearIf: (id) => attempt(() => {
                if (localStorage.getItem(key) === id) {
                    localStorage.removeItem(key);
                }
            })
        }
    };
})();
