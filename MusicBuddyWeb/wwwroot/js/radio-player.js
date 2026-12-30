// Standalone internet radio player. Plain HTML5 Audio — live streams need no
// gapless machinery. Stations are objects: { id, name, streamUrl, faviconUrl, stationUuid, tags }.
var radioPlayer = (function () {
    var audio = new Audio();
    audio.preload = 'none';
    audio.volume = volumeSetting.getVolume();

    var current = null;
    var statusText = '';
    var stateChangedCallbacks = [];

    function setStatus(text) {
        statusText = text;
        notify();
    }

    function notify() {
        for (var i = 0; i < stateChangedCallbacks.length; i++) stateChangedCallbacks[i]();
    }

    function isHttpsPage() {
        return window.location.protocol === 'https:';
    }

    function isHttpUrl(url) {
        return /^http:\/\//i.test(url || '');
    }

    audio.addEventListener('playing', function () {
        setStatus('Playing');
    });

    audio.addEventListener('pause', function () {
        if (current) setStatus('Paused');
    });

    audio.addEventListener('waiting', function () {
        setStatus('Buffering\u2026');
    });

    audio.addEventListener('error', function () {
        if (!current) return;
        setStatus('Could not play this stream' + (isHttpUrl(current.streamUrl) ? ' (HTTP streams are blocked on HTTPS pages)' : ''));
    });

    return {
        play: function (station) {
            if (!station || !station.streamUrl) return;

            // An https page cannot load http:// streams — refuse with a clear message
            // instead of a cryptic media error.
            if (isHttpsPage() && isHttpUrl(station.streamUrl)) {
                current = station;
                setStatus('This station is HTTP-only and cannot play on an HTTPS page');
                notify();
                return;
            }

            var isSame = current && current.streamUrl === station.streamUrl;
            current = station;
            notify();

            if (isSame && !audio.paused) return;
            if (isSame && audio.paused && audio.src) {
                audio.play().catch(function () {});
                return;
            }

            audio.src = station.streamUrl;
            setStatus('Connecting\u2026');
            audio.play().catch(function () {
                setStatus('Playback was blocked by the browser');
            });
        },

        stop: function () {
            audio.pause();
            audio.removeAttribute('src');
            audio.load();
            if (current) setStatus('Stopped');
        },

        toggle: function () {
            if (!current) return;
            if (audio.paused) {
                // Re-route through play(): stop() clears audio.src, so a bare
                // audio.play() would silently do nothing after a stop.
                radioPlayer.play(current);
            } else {
                audio.pause();
            }
        },

        setVolume: function (value) {
            audio.volume = Math.max(0, Math.min(1, value));
        },

        getVolume: function () {
            return audio.volume;
        },

        getState: function () {
            return {
                station: current,
                playing: !!current && !audio.paused,
                status: statusText
            };
        },

        isCurrent: function (station) {
            return !!current && !!station && current.streamUrl === station.streamUrl;
        },

        setOnStateChanged: function (fn) {
            if (stateChangedCallbacks.indexOf(fn) === -1) stateChangedCallbacks.push(fn);
        }
    };
})();
