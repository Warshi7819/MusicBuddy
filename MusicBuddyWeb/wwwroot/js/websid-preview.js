// Lightweight webSID-based preview player for the Playlist Manager.
// Uses the same ScriptNodePlayer/SIDBackendAdapter stack as the SID Player
// page, but is fully standalone: no DOM coupling, no VU meter.
var websidPreview = (function () {
    var backend = null;
    var player = null;
    var initialized = false;
    var initPromise = null;
    var playing = false;
    var currentPath = null;
    var onEndedCallbacks = [];

    volumeSetting.subscribe(function (value) {
        if (player) player.setVolume(value);
    });

    function notifyEnded() {
        playing = false;
        for (var i = 0; i < onEndedCallbacks.length; i++) onEndedCallbacks[i]();
    }

    function initBackend() {
        if (initPromise) return initPromise;
        initPromise = new Promise(function (resolve, reject) {
            backend = new SIDBackendAdapter();
            ScriptNodePlayer.initialize(backend, notifyEnded, undefined, true).then(function () {
                initialized = true;
                player = ScriptNodePlayer.getInstance();
                player.setVolume(volumeSetting.getVolume());
                resolve();
            }, reject);
        });
        return initPromise;
    }

    function loadAndPlay(path, subtune) {
        currentPath = path;
        var options = {};
        options.track = (typeof subtune === 'number' && subtune >= 0) ? subtune : -1;
        options.timeout = -1;
        options.traceSID = false;
        return ScriptNodePlayer.loadMusicFromURL(path, options,
            function () { notifyEnded(); },
            function () { notifyEnded(); }
        ).then(function () {
            player.setVolume(volumeSetting.getVolume());
            player.resume();
            playing = true;
        }, function () {
            notifyEnded();
        });
    }

    return {
        play: function (path, subtune) {
            if (!path) return;
            if (!initialized) {
                initBackend().then(function () { loadAndPlay(path, subtune); });
            } else {
                loadAndPlay(path, subtune);
            }
        },

        pause: function () {
            if (!player) return;
            player.pause();
            playing = false;
        },

        resume: function () {
            if (!player || !currentPath) return;
            player.resume();
            playing = true;
        },

        stop: function () {
            if (!player) return;
            player.pause();
            playing = false;
            currentPath = null;
        },

        isPlaying: function () {
            return playing;
        },

        setOnEnded: function (fn) {
            if (onEndedCallbacks.indexOf(fn) === -1) onEndedCallbacks.push(fn);
        }
    };
})();
