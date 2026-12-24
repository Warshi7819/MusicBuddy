(function () {
    var SCROLL_KEY = 'artists-scroll';

    function isArtistsPage() {
        return !!document.getElementById('artists-container');
    }

    document.addEventListener('click', function (e) {
        if (!isArtistsPage()) return;
        var link = e.target.closest('a[href*="/Albums?artist="]');
        if (link) {
            sessionStorage.setItem(SCROLL_KEY, window.scrollY.toString());
        }
    });

    document.addEventListener('htmx:afterSwap', function (e) {
        if (e.detail.target && e.detail.target.id === 'artists-container') {
            var saved = sessionStorage.getItem(SCROLL_KEY);
            if (saved) {
                sessionStorage.removeItem(SCROLL_KEY);
                requestAnimationFrame(function () {
                    window.scrollTo(0, parseInt(saved, 10));
                });
            }
        }
    });
})();

// Albums page: pick which album art represents the artist.
// Global scope — called from the buttons' inline onclick.
function setArtistArt(btn) {
    var artistPath = btn.dataset.artistPath;
    var albumPath = btn.dataset.albumPath;
    fetch('/api/artistart?artistPath=' + encodeURIComponent(artistPath) +
          '&albumPath=' + encodeURIComponent(albumPath), { method: 'PUT' })
        .then(function (res) {
            if (!res.ok) throw new Error('Save failed');
            document.querySelectorAll('.album-art-btn[data-action="set-artist-art"]').forEach(function (b) {
                if (b.dataset.artistPath === artistPath) {
                    b.className = 'btn btn-outline-secondary btn-sm mt-2 album-art-btn';
                    b.innerHTML = '<i class="bi bi-image me-1"></i><span>Use as artist image</span>';
                }
            });
            btn.className = 'btn btn-success btn-sm mt-2 album-art-btn';
            btn.innerHTML = '<i class="bi bi-check me-1"></i><span>Selected</span>';
        })
        .catch(function () {});
}
