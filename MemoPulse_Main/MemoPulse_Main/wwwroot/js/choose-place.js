// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
// Choose a place: search, tap the map, pick a radius, then submit the form. (Leaflet 2.0, loaded as a module after map.js)
(function () {
  'use strict';

  var cfg = JSON.parse(document.getElementById('cp-config').textContent);
  var sel = cfg.selected;

  var el = {
    q: document.getElementById('q'),
    clear: document.getElementById('q-clear'),
    results: document.getElementById('results'),
    id: document.getElementById('f-id'),
    lat: document.getElementById('f-lat'),
    lng: document.getElementById('f-lng'),
    address: document.getElementById('f-address'),
    radius: document.getElementById('f-radius'),
    name: document.getElementById('f-name'),
    category: document.getElementById('f-category'),
    rLabel: document.getElementById('r-label'),
    rBig: document.getElementById('r-big'),
    chips: document.getElementById('radius-chips'),
    customBox: document.getElementById('custom-radius'),
    customInput: document.getElementById('custom-input'),
    useBtn: document.getElementById('use-btn')
  };

  var fix = window.MemoPulse && MemoPulse.getPosition();
  var start = sel ? [sel.lat, sel.lng] : fix ? [fix.lat, fix.lng] : MPMap.DEFAULT_CENTER;
  var radius = sel ? sel.radiusM : 150;
  var hasPoint = !!sel;

  // const map = new LeafletMap('choose-map').setView([lat, lng], 16) + tile layer: see MPMap.create in map.js
  var map = MPMap.create('choose-map', start, sel || fix ? 16 : 5);
  var userMovedMap = false;
  map.on('dragstart', function () { userMovedMap = true; });
  var marker = MPMap.marker(start, sel ? sel.category : 'Other', true);
  var circle = MPMap.circle(start, radius);
  if (hasPoint) { marker.addTo(map); circle.addTo(map); }

  function centerOnPosition(pos) {
    if (!sel && !hasPoint && !userMovedMap) map.setView([pos.lat, pos.lng], 16);
  }

  if (!sel) window.addEventListener('mp:position', function (e) { centerOnPosition(e.detail); });

  // Start near the user when there is no saved place being edited.
  if (!sel && navigator.geolocation) {
    if (fix) centerOnPosition(fix);
    else navigator.geolocation.getCurrentPosition(function (p) {
      centerOnPosition({ lat: p.coords.latitude, lng: p.coords.longitude });
    }, function () {}, { enableHighAccuracy: true, maximumAge: 30000, timeout: 8000 });
  }

  // ------------------------------------------------------------ state helpers
  function setPoint(lat, lng) {
    hasPoint = true;
    marker.setLatLng([lat, lng]); circle.setLatLng([lat, lng]);
    if (!map.hasLayer(marker)) { marker.addTo(map); circle.addTo(map); }
    el.lat.value = lat.toFixed(6);
    el.lng.value = lng.toFixed(6);
    validate();
  }

  function setRadius(r) {
    radius = Math.max(50, Math.min(5000, Math.round(r)));
    circle.setRadius(radius);
    el.radius.value = radius;
    el.rLabel.textContent = radius;
    el.rBig.textContent = radius + ' m';
    var preset = [100, 150, 300].indexOf(radius) !== -1;
    Array.prototype.forEach.call(el.chips.querySelectorAll('.chip-btn'), function (b) {
      b.classList.toggle('on', b.dataset.r === 'custom' ? !preset : +b.dataset.r === radius);
    });
    if (hasPoint) map.fitBounds(circle.getBounds().pad(0.6), { maxZoom: 18, animate: true });
  }

  function validate() {
    el.useBtn.disabled = !(hasPoint && el.name.value.trim().length > 0);
  }

  function choose(item) {
    el.id.value = item.id || item.placeId || 0;
    el.address.value = item.address || '';
    el.name.value = item.name || '';
    if (item.category) el.category.value = item.category;
    setPoint(item.lat, item.lng);
    if (item.radiusM) setRadius(item.radiusM);
    map.setView([item.lat, item.lng], 17);
    el.results.innerHTML = '';
  }

  // ------------------------------------------------------------ search
  function esc(s) { var d = document.createElement('div'); d.textContent = s == null ? '' : s; return d.innerHTML; }

  function render(data) {
    el.results.innerHTML = '';
    var all = (data.saved || []).map(function (x) { x.isSaved = true; return x; }).concat(data.found || []);
    if (!all.length) {
      var none = document.createElement('li');
      none.className = 'none';
      none.textContent = el.q.value.trim().length < 3 ? 'Type at least 3 letters, or tap the map to drop a pin.' : 'No matches. Tap the map to drop a pin instead.';
      el.results.appendChild(none);
      return;
    }
    var fix = window.MemoPulse && MemoPulse.getPosition();
    all.forEach(function (item) {
      var li = document.createElement('li');
      var btn = document.createElement('button');
      btn.type = 'button';
      var dist = fix ? MemoPulse.fmtDist(MemoPulse.distance(fix.lat, fix.lng, item.lat, item.lng)) : '';
      btn.innerHTML =
        '<span class="res-ico">' + (MPMap.EMOJI[item.category] || '📍') + '</span>' +
        '<span class="res-main"><div class="res-name">' + esc(item.name) + (item.isSaved ? ' · saved' : '') + '</div>' +
        '<div class="res-addr">' + esc(item.address) + '</div></span>' +
        '<span class="res-dist">' + esc(dist) + '</span>';
      btn.addEventListener('click', function () { choose(item); });
      li.appendChild(btn);
      el.results.appendChild(li);
    });
  }

  var timer = null, seq = 0;
  function search() {
    var q = el.q.value.trim();
    el.clear.hidden = q.length === 0;
    clearTimeout(timer);
    timer = setTimeout(function () {
      var mine = ++seq;
      fetch(cfg.searchUrl + '?q=' + encodeURIComponent(q))
        .then(function (r) { return r.json(); })
        .then(function (data) { if (mine === seq) render(data); })
        .catch(function () { /* ignore */ });
    }, 500);
  }

  el.q.addEventListener('input', search);
  el.q.addEventListener('focus', function () { if (!el.results.children.length) search(); });
  el.clear.addEventListener('click', function () { el.q.value = ''; el.results.innerHTML = ''; el.clear.hidden = true; });
  el.q.addEventListener('keydown', function (e) { if (e.key === 'Enter') e.preventDefault(); });

  // ------------------------------------------------------------ map + form events
  // Like the quick start's  map.on('click', onMapClick)  : tapping the map moves the pin there.
  map.on('click', function (e) {
    el.id.value = el.id.value || 0;
    setPoint(e.latlng.lat, e.latlng.lng);
    if (!el.address.value) el.address.value = e.latlng.lat.toFixed(5) + ', ' + e.latlng.lng.toFixed(5);
  });
  marker.on('dragend', function () { var ll = marker.getLatLng(); setPoint(ll.lat, ll.lng); });

  el.chips.addEventListener('click', function (e) {
    var b = e.target.closest('.chip-btn');
    if (!b) return;
    if (b.dataset.r === 'custom') {
      el.customBox.hidden = false;
      el.customInput.value = radius;
      el.customInput.focus();
      Array.prototype.forEach.call(el.chips.querySelectorAll('.chip-btn'), function (x) { x.classList.toggle('on', x === b); });
    } else {
      el.customBox.hidden = true;
      setRadius(+b.dataset.r);
    }
  });
  el.customInput.addEventListener('input', function () { var v = +el.customInput.value; if (v >= 50) setRadius(v); });

  el.name.addEventListener('input', validate);
  document.getElementById('place-form').addEventListener('keydown', function (e) {
    if (e.key === 'Enter' && e.target.tagName === 'INPUT') e.preventDefault();
  });

  // ------------------------------------------------------------ initial state
  setRadius(radius);
  if (sel) { el.name.value = sel.name; el.address.value = sel.address || ''; }
  validate();
})();
