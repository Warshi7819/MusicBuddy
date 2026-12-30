var volumeSetting = (function () {
    var STORAGE_KEY = 'MusicBuddyVolume';
    var DEFAULT_VOLUME = 0.8;
    var listeners = [];
    var volume = readStoredVolume();

    function normalizeVolume(value) {
        var parsed = Number(value);
        if (!Number.isFinite(parsed)) return DEFAULT_VOLUME;
        return Math.max(0, Math.min(1, parsed));
    }

    function readStoredVolume(value) {
        if (value === undefined) {
            try {
                value = window.localStorage.getItem(STORAGE_KEY);
            } catch (e) {
                return DEFAULT_VOLUME;
            }
        }
        if (value === null || typeof value !== 'string' || value.trim() === '') {
            return DEFAULT_VOLUME;
        }
        return normalizeVolume(Number(value) / 100);
    }

    function notifyListeners() {
        listeners.slice().forEach(function (listener) {
            listener(volume);
        });
    }

    function getVolume() {
        return volume;
    }

    function setVolume(value) {
        var next = normalizeVolume(value);
        var changed = next !== volume;
        volume = next;
        try {
            window.localStorage.setItem(STORAGE_KEY, String(volume * 100));
        } catch (e) {
            // Keep using the in-memory value when storage is unavailable.
        }
        if (changed) notifyListeners();
    }

    function subscribe(listener) {
        if (typeof listener !== 'function') return function () {};
        listeners.push(listener);
        listener(volume);
        return function () {
            var index = listeners.indexOf(listener);
            if (index !== -1) listeners.splice(index, 1);
        };
    }

    function bindSlider(id, applyVolume) {
        var input = document.getElementById(id);
        if (!input) return function () {};

        function sync(value) {
            input.value = Math.round(value * 100);
            if (typeof applyVolume === 'function') applyVolume(value);
        }

        function onInput() {
            setVolume(Number(input.value) / 100);
        }

        var unsubscribe = subscribe(sync);
        input.addEventListener('input', onInput);
        return function () {
            unsubscribe();
            input.removeEventListener('input', onInput);
        };
    }

    window.addEventListener('storage', function (event) {
        if (event.key !== STORAGE_KEY && event.key !== null) return;
        var next = event.key === null ? DEFAULT_VOLUME : readStoredVolume(event.newValue);
        if (next === volume) return;
        volume = next;
        notifyListeners();
    });

    return {
        getVolume: getVolume,
        setVolume: setVolume,
        subscribe: subscribe,
        bindSlider: bindSlider
    };
})();
