// Radio page controller: My Stations (add/edit/delete) + Browse (radio-browser.info).
(function () {
    // --- Helpers ---

    function $(id) { return document.getElementById(id); }

    function escapeHtml(s) {
        var d = document.createElement('div');
        d.appendChild(document.createTextNode(s || ''));
        return d.innerHTML;
    }

    function token() {
        return document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    }

    function apiFetch(url, options) {
        return fetch(url, Object.assign({
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token()
            }
        }, options || {}));
    }

    function toast(message, isError) {
        var c = $('radio-toast-container');
        if (!c) return;
        var t = document.createElement('div');
        t.className = 'pe-toast' + (isError ? ' pe-toast-error' : '');
        t.textContent = message;
        c.appendChild(t);
        setTimeout(function () {
            t.classList.add('pe-toast-out');
            setTimeout(function () { t.remove(); }, 300);
        }, 3500);
    }

    var regionNames = null;
    try { regionNames = new Intl.DisplayNames(['en'], { type: 'region' }); } catch (e) { }

    function countryName(code) {
        if (!code) return '';
        try {
            return (regionNames && regionNames.of(code)) || code;
        } catch (e) {
            return code;
        }
    }

    function isHttpUrl(url) {
        return /^http:\/\//i.test(url || '');
    }

    // --- Card rendering ---

    function thumbHtml(faviconUrl, name, extraClass) {
        var letter = (name || '?').trim().charAt(0).toUpperCase() || '?';
        var img = faviconUrl
            ? '<img src="' + escapeHtml(faviconUrl) + '" alt="" loading="lazy" onerror="this.remove()">'
            : '';
        return '<div class="radio-thumb ' + (extraClass || '') + '">' +
            '<div class="radio-thumb-fallback">' + escapeHtml(letter) + '</div>' + img +
            '</div>';
    }

    function stationCardHtml(station, mode) {
        var isHttp = isHttpUrl(station.streamUrl);
        var badges = '';
        if (isHttp) badges += '<span class="badge bg-secondary">HTTP</span> ';
        if (station.bitrate) badges += '<span class="badge bg-dark bg-opacity-50">' + escapeHtml(station.codec || 'Audio') + ' ' + station.bitrate + 'k</span>';

        var buttons;
        if (mode === 'mine') {
            buttons =
                '<button type="button" class="btn btn-sm btn-outline-primary radio-edit-btn" title="Edit"><i class="bi bi-pencil"></i></button> ' +
                '<button type="button" class="btn btn-sm btn-outline-danger radio-delete-btn" title="Delete"><i class="bi bi-trash"></i></button>';
        } else {
            buttons = '<button type="button" class="btn btn-sm btn-primary radio-add-btn"><i class="bi bi-plus-lg me-1"></i>Add</button>';
        }

        return '<div class="col-6 col-md-4 col-lg-3">' +
            '<div class="card radio-card h-100" data-stream-url="' + escapeHtml(station.streamUrl) + '">' +
            thumbHtml(station.faviconUrl, station.name) +
            '<div class="card-body p-2">' +
            '<div class="fw-semibold text-truncate" title="' + escapeHtml(station.name) + '">' + escapeHtml(station.name) + '</div>' +
            '<div class="small text-muted text-truncate">' + escapeHtml(station.tags || station.countryCode || '') + '</div>' +
            '</div>' +
            '<div class="card-footer d-flex align-items-center justify-content-between gap-1 py-1">' +
            '<div class="small text-muted text-truncate">' + badges + '</div>' +
            '<div class="d-flex gap-1 flex-shrink-0">' + buttons + '</div>' +
            '</div>' +
            '</div>' +
            '</div>';
    }

    // --- My Stations ---

    var myStations = [];

    function loadMyStations() {
        return fetch('/Radio?handler=Stations')
            .then(function (r) { return r.json(); })
            .then(function (list) {
                myStations = list || [];
                renderMyStations();
            })
            .catch(function () {
                toast('Could not load your stations', true);
            });
    }

    function renderMyStations() {
        var grid = $('radio-mine-grid');
        var empty = $('radio-mine-empty');
        $('radio-mine-count').textContent = myStations.length + (myStations.length === 1 ? ' station' : ' stations');
        empty.style.display = myStations.length ? 'none' : '';
        grid.innerHTML = myStations.map(function (s) {
            return stationCardHtml({
                name: s.name,
                streamUrl: s.streamUrl,
                faviconUrl: s.faviconUrl,
                tags: s.tags,
                countryCode: s.countryCode
            }, 'mine');
        }).join('');

        var cards = grid.querySelectorAll('.radio-card');
        cards.forEach(function (card, i) {
            var station = myStations[i];
            card.addEventListener('click', function () { playStation(toPlayerStation(station)); });
            card.querySelector('.radio-edit-btn').addEventListener('click', function (e) {
                e.stopPropagation();
                openEditModal(station);
            });
            card.querySelector('.radio-delete-btn').addEventListener('click', function (e) {
                e.stopPropagation();
                deleteStation(station);
            });
        });
        highlightPlaying();
    }

    function toPlayerStation(s) {
        return {
            id: s.id || null,
            name: s.name,
            streamUrl: s.streamUrl || s.urlResolved || s.url,
            faviconUrl: s.faviconUrl || s.favicon,
            stationUuid: s.stationUuid,
            tags: s.tags
        };
    }

    // --- Edit modal ---

    function openEditModal(station) {
        $('radio-edit-title').textContent = station ? 'Edit station' : 'Add station';
        $('radio-edit-id').value = station ? station.id : '';
        $('radio-edit-uuid').value = station ? (station.stationUuid || '') : '';
        $('radio-edit-name').value = station ? station.name : '';
        $('radio-edit-stream').value = station ? station.streamUrl : '';
        $('radio-edit-homepage').value = station ? (station.homepageUrl || '') : '';
        $('radio-edit-favicon').value = station ? (station.faviconUrl || '') : '';
        $('radio-edit-tags').value = station ? (station.tags || '') : '';
        $('radio-edit-country').value = station ? (station.countryCode || '') : '';
        new bootstrap.Modal($('radio-edit-modal')).show();
    }

    function saveModal() {
        var id = $('radio-edit-id').value;
        var body = JSON.stringify({
            name: $('radio-edit-name').value,
            streamUrl: $('radio-edit-stream').value,
            homepageUrl: $('radio-edit-homepage').value || null,
            faviconUrl: $('radio-edit-favicon').value || null,
            tags: $('radio-edit-tags').value || null,
            countryCode: $('radio-edit-country').value || null,
            stationUuid: $('radio-edit-uuid').value || null
        });

        if (!$('radio-edit-name').value.trim() || !$('radio-edit-stream').value.trim()) {
            toast('Name and stream URL are required', true);
            return;
        }

        var req = id
            ? apiFetch('/Radio?handler=Update&id=' + encodeURIComponent(id), { method: 'POST', body: body })
            : apiFetch('/Radio?handler=Save', { method: 'POST', body: body });

        req.then(function (r) {
            if (!r.ok) return r.json().then(function (e) { throw new Error(e.message || 'Save failed'); });
            bootstrap.Modal.getInstance($('radio-edit-modal')).hide();
            toast(id ? 'Station updated' : 'Station added');
            return loadMyStations();
        }).catch(function (e) {
            toast(e.message || 'Could not save station', true);
        });
    }

    function deleteStation(station) {
        musicbuddyConfirm('Delete station "' + station.name + '"?', { confirmText: 'Delete' }).then(function (ok) {
            if (!ok) return;
            apiFetch('/Radio?handler=Delete&id=' + encodeURIComponent(station.id), { method: 'POST' })
                .then(function (r) {
                    if (!r.ok) throw new Error('Delete failed');
                    toast('Station deleted');
                    return loadMyStations();
                })
                .catch(function () { toast('Could not delete station', true); });
        });
    }

    // --- Browse ---

    var browsePage = 1;
    var browseBusy = false;
    var browseLoaded = false;

    function browseFilters() {
        return {
            name: $('radio-filter-name').value.trim(),
            countrycode: $('radio-filter-country').value,
            tag: $('radio-filter-tag').value,
            order: $('radio-filter-order').value,
            includeHttp: $('radio-filter-include-http').checked
        };
    }

    function searchBrowse(resetPage) {
        if (browseBusy) return;
        if (resetPage) browsePage = 1;
        browseBusy = true;

        var f = browseFilters();
        var url = '/Radio?handler=Search&page=' + browsePage +
            '&order=' + encodeURIComponent(f.order) +
            '&includeHttp=' + f.includeHttp +
            (f.name ? '&name=' + encodeURIComponent(f.name) : '') +
            (f.countrycode ? '&countrycode=' + encodeURIComponent(f.countrycode) : '') +
            (f.tag ? '&tag=' + encodeURIComponent(f.tag) : '');

        if (resetPage) $('radio-browse-grid').innerHTML = '<div class="text-center py-4 col-12"><div class="spinner-border text-primary" role="status"></div></div>';
        $('radio-browse-empty').style.display = 'none';

        fetch(url)
            .then(function (r) {
                if (!r.ok) throw new Error('Search failed');
                return r.json();
            })
            .then(function (list) {
                var grid = $('radio-browse-grid');
                if (resetPage) grid.innerHTML = '';
                if (!list.length && resetPage) {
                    $('radio-browse-empty').style.display = '';
                }
                grid.insertAdjacentHTML('beforeend', list.map(function (s) {
                    return stationCardHtml({
                        name: s.name,
                        streamUrl: s.urlResolved || s.url,
                        faviconUrl: s.favicon,
                        tags: s.tags,
                        countryCode: s.countryCode,
                        codec: s.codec,
                        bitrate: s.bitrate
                    }, 'browse');
                }).join(''));

                // Wire up the freshly added cards.
                var cards = grid.querySelectorAll('.radio-card:not([data-wired])');
                cards.forEach(function (card) {
                    card.setAttribute('data-wired', '1');
                    var streamUrl = card.dataset.streamUrl;
                    var station = list.filter(function (s) { return (s.urlResolved || s.url) === streamUrl; })[0];
                    card.addEventListener('click', function () { playStation(toPlayerStation(station)); });
                    var addBtn = card.querySelector('.radio-add-btn');
                    if (addBtn) addBtn.addEventListener('click', function (e) {
                        e.stopPropagation();
                        addFromBrowse(station);
                    });
                });

                $('radio-load-more').style.display = list.length >= 24 ? '' : 'none';
                highlightPlaying();
            })
            .catch(function () {
                toast('radio-browser.info is unreachable', true);
                $('radio-browse-grid').innerHTML = '';
            })
            .finally(function () {
                browseBusy = false;
            });
    }

    function addFromBrowse(s) {
        apiFetch('/Radio?handler=Save', {
            method: 'POST',
            body: JSON.stringify({
                name: s.name,
                streamUrl: s.urlResolved || s.url,
                homepageUrl: s.homepage || null,
                faviconUrl: s.favicon || null,
                tags: s.tags || null,
                countryCode: s.countryCode || null,
                stationUuid: s.stationUuid || null
            })
        }).then(function (r) {
            if (!r.ok) return r.json().then(function (e) { throw new Error(e.message || 'Add failed'); });
            toast('Added "' + s.name + '" to My Stations');
            return loadMyStations();
        }).catch(function (e) {
            toast(e.message || 'Could not add station', true);
        });
    }

    function loadFilterOptions() {
        fetch('/Radio?handler=Countries')
            .then(function (r) { return r.json(); })
            .then(function (list) {
                var sel = $('radio-filter-country');
                (list || []).forEach(function (c) {
                    var opt = document.createElement('option');
                    opt.value = c.code;
                    opt.textContent = countryName(c.code) + ' (' + c.stationCount + ')';
                    sel.appendChild(opt);
                });
            })
            .catch(function () { });

        fetch('/Radio?handler=Tags')
            .then(function (r) { return r.json(); })
            .then(function (list) {
                var sel = $('radio-filter-tag');
                (list || []).slice(0, 100).forEach(function (t) {
                    var opt = document.createElement('option');
                    opt.value = t.name;
                    opt.textContent = t.name + ' (' + t.stationCount + ')';
                    sel.appendChild(opt);
                });
            })
            .catch(function () { });

        // Quick tag pills (curated — the API's tag counts are unreliable).
        var pills = ['jazz', 'rock', 'pop', 'classical', 'news', 'talk', '80s', 'ambient', 'electronic', 'oldies'];
        $('radio-tag-pills').innerHTML = pills.map(function (t) {
            return '<button type="button" class="btn btn-outline-secondary btn-sm radio-tag-pill" data-tag="' + t + '">' + t + '</button>';
        }).join('');
        document.querySelectorAll('.radio-tag-pill').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var tag = btn.dataset.tag;
                var sel = $('radio-filter-tag');
                if (!Array.from(sel.options).some(function (o) { return o.value === tag; })) {
                    var opt = document.createElement('option');
                    opt.value = tag;
                    opt.textContent = tag;
                    sel.appendChild(opt);
                }
                sel.value = tag;
                searchBrowse(true);
            });
        });
    }

    // --- Playback ---

    var lastReportedStation = null;

    function playStation(station) {
        radioPlayer.play(station);
    }

    function reportClick(station) {
        if (!station || !station.stationUuid) return;
        apiFetch('/Radio?handler=Click', {
            method: 'POST',
            body: JSON.stringify({ stationUuid: station.stationUuid })
        }).catch(function () { });
    }

    function highlightPlaying() {
        var state = radioPlayer.getState();
        document.querySelectorAll('.radio-card').forEach(function (card) {
            card.classList.toggle('radio-card-playing',
                !!state.station && card.dataset.streamUrl === state.station.streamUrl);
        });
    }

    function syncPlayerUi() {
        var state = radioPlayer.getState();
        $('radio-now-title').textContent = state.station ? state.station.name : 'No station selected';
        $('radio-now-sub').textContent = state.station ? (state.station.tags || '') : 'Pick a station below to start listening';
        $('radio-status').textContent = state.status || '';

        var thumb = $('radio-now-thumb');
        if (state.station && state.station.faviconUrl) {
            thumb.innerHTML = '<div class="radio-thumb-fallback"><i class="bi bi-broadcast"></i></div>' +
                '<img src="' + escapeHtml(state.station.faviconUrl) + '" alt="" onerror="this.remove()">';
        } else {
            thumb.innerHTML = '<div class="radio-thumb-fallback"><i class="bi bi-broadcast"></i></div>';
        }

        $('radio-play').innerHTML = state.playing
            ? '<i class="bi bi-pause-fill"></i>'
            : '<i class="bi bi-play-fill"></i>';
        highlightPlaying();
    }

    // --- Tabs ---

    function switchTab(tab) {
        document.querySelectorAll('#radio-tabs .nav-link').forEach(function (el) {
            el.classList.toggle('active', el.dataset.radioTab === tab);
        });
        $('radio-pane-mine').style.display = tab === 'mine' ? '' : 'none';
        $('radio-pane-browse').style.display = tab === 'browse' ? '' : 'none';

        if (tab === 'browse' && !browseLoaded) {
            browseLoaded = true;
            loadFilterOptions();
            searchBrowse(true);
        } else if (tab === 'mine') {
            loadMyStations();
        }
    }

    // --- Init ---

    document.addEventListener('DOMContentLoaded', function () {
        // Tabs
        document.querySelectorAll('[data-radio-tab]').forEach(function (el) {
            el.addEventListener('click', function (e) {
                e.preventDefault();
                switchTab(el.dataset.radioTab);
            });
        });

        // Player strip
        $('radio-play').addEventListener('click', function () {
            var state = radioPlayer.getState();
            if (!state.station) {
                toast('Select a station first');
                return;
            }
            radioPlayer.toggle();
        });
        $('radio-stop').addEventListener('click', function () { radioPlayer.stop(); });
        $('radio-volume').addEventListener('input', function () {
            radioPlayer.setVolume(this.value / 100);
        });
        radioPlayer.setOnStateChanged(function () {
            syncPlayerUi();
            var state = radioPlayer.getState();
            if (state.playing && lastReportedStation !== state.station) {
                lastReportedStation = state.station;
                reportClick(state.station);
            }
        });

        // My Stations
        $('radio-add-btn').addEventListener('click', function () { openEditModal(null); });
        $('radio-edit-save').addEventListener('click', saveModal);

        // Browse
        $('radio-search-btn').addEventListener('click', function () { searchBrowse(true); });
        $('radio-filter-name').addEventListener('keydown', function (e) {
            if (e.key === 'Enter') searchBrowse(true);
        });
        $('radio-filter-country').addEventListener('change', function () { searchBrowse(true); });
        $('radio-filter-tag').addEventListener('change', function () { searchBrowse(true); });
        $('radio-filter-order').addEventListener('change', function () { searchBrowse(true); });
        $('radio-filter-include-http').addEventListener('change', function () { searchBrowse(true); });
        $('radio-load-more').addEventListener('click', function () {
            browsePage++;
            searchBrowse(false);
        });

        loadMyStations().then(syncPlayerUi);
    });
})();
