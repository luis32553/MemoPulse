// MemoPulse virtual geofence. Runs on every page while MemoPulse is open in a browser tab.
//
//  - watches the device's GPS position
//  - compares it with every saved place using the haversine distance
//  - on enter / exit, tells the server (POST Alerts/Triggered), which applies the rules
//    (direction, weekday, time window, cooldown) and returns any alerts to show
//  - polls the server every 30 s for due time reminders and finished snoozes
//
// A web page cannot monitor regions in the background. When the tab is closed or the phone
// is locked, this stops. See README.md.
(function () {
  'use strict';

  var LS_INSIDE = 'mp-inside';
  var base = document.body.dataset.base || '/';
  var page = (document.body.dataset.page || '').toLowerCase();

  function $(s, r) { return (r || document).querySelector(s); }
  function $$(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); }
  function token() { var el = $('#af input[name="__RequestVerificationToken"]'); return el ? el.value : ''; }

  function post(url, body) {
    return fetch(base + url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
      body: JSON.stringify(body || {})
    }).then(function (r) {
      if (!r.ok) throw new Error(url + ' ' + r.status);
      return r.json();
    });
  }

  // ------------------------------------------------------------ distance
  function distance(lat1, lon1, lat2, lon2) {
    var R = 6371000, rad = Math.PI / 180;
    var dLat = (lat2 - lat1) * rad, dLon = (lon2 - lon1) * rad;
    var a = Math.sin(dLat / 2) * Math.sin(dLat / 2) +
            Math.cos(lat1 * rad) * Math.cos(lat2 * rad) * Math.sin(dLon / 2) * Math.sin(dLon / 2);
    return 2 * R * Math.asin(Math.sqrt(a));
  }
  function fmtDist(m) { return m < 1000 ? Math.round(m) + ' m' : (m / 1000).toFixed(1) + ' km'; }

  // ------------------------------------------------------------ sound + toasts + notifications
  var LS_MUTED = 'mp-sound-muted';
  var audioCtx = null;

  function getAudioCtx() {
    if (audioCtx) return audioCtx;
    var Ctx = window.AudioContext || window.webkitAudioContext;
    if (!Ctx) return null;
    audioCtx = new Ctx();
    return audioCtx;
  }

  function unlockAudio() {
    try {
      var ctx = getAudioCtx();
      if (ctx && ctx.state === 'suspended') ctx.resume().catch(function () {});
    } catch (e) { /* ignore */ }
  }

  function isMuted() {
    try { return localStorage.getItem(LS_MUTED) === '1'; } catch (e) { return false; }
  }

  function refreshSoundButton() {
    var btn = $('#sound-mute-btn');
    if (!btn) return;
    var muted = isMuted();
    btn.textContent = muted ? 'Sound: Muted' : 'Sound: On';
    btn.setAttribute('aria-pressed', muted ? 'true' : 'false');
  }

  function setMuted(muted) {
    try {
      if (muted) localStorage.setItem(LS_MUTED, '1');
      else localStorage.removeItem(LS_MUTED);
    } catch (e) { /* ignore */ }
    refreshSoundButton();
  }

  function playChime(ctx) {
    var now = ctx.currentTime;
    var notes = [659.25, 880, 1046.5];
    notes.forEach(function (freq, idx) {
      var start = now + idx * 0.11;
      var osc = ctx.createOscillator();
      var gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(freq, start);
      gain.gain.setValueAtTime(0.0001, start);
      gain.gain.exponentialRampToValueAtTime(0.22, start + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.35);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(start);
      osc.stop(start + 0.36);
    });
  }

  function playSound(force, onBlocked) {
    if (!force && isMuted()) return;
    try {
      var ctx = getAudioCtx();
      if (!ctx) return;
      if (ctx.state === 'suspended') {
        var settled = false;
        ctx.resume().then(function () {
          settled = true;
          if (ctx.state === 'running') playChime(ctx);
          else if (onBlocked) onBlocked();
        }).catch(function () {
          settled = true;
          if (onBlocked) onBlocked();
        });
        setTimeout(function () {
          if (!settled && ctx.state !== 'running' && onBlocked) onBlocked();
        }, 200);
      } else {
        playChime(ctx);
      }
    } catch (e) { /* ignore */ }
  }

  function toast(a, soundBlocked) {
    var box = $('#toasts');
    if (!box) return;
    var el = document.createElement('div');
    el.className = 'toast';
    var text = document.createElement('div');
    var b = document.createElement('b'); b.textContent = a.title;
    var s = document.createElement('span');
    s.textContent = soundBlocked ? a.body + ' · Tap anywhere for sound' : a.body;
    text.appendChild(b); text.appendChild(s);
    var link = document.createElement('a'); link.href = base + 'Alerts'; link.textContent = 'View';
    var close = document.createElement('button'); close.type = 'button'; close.textContent = '✕';
    close.addEventListener('click', function () { el.remove(); });
    el.appendChild(text); el.appendChild(link); el.appendChild(close);
    box.appendChild(el);
    setTimeout(function () { el.remove(); }, 15000);
  }

  function notify(a) {
    if (!('Notification' in window) || Notification.permission !== 'granted') return;
    try { new Notification('MemoPulse · ' + a.title, { body: a.body, tag: 'mp-' + a.alertId, silent: false }); } catch (e) { /* ignore */ }
  }

  function showAlerts(list, skipReload) {
    if (!list || !list.length) return;
    var pendingSound = false;
    playSound(false, function () { pendingSound = true; });
    if ('vibrate' in navigator) {
      try { navigator.vibrate([120, 60, 120]); } catch (e) { /* ignore */ }
    }
    setTimeout(function () {
      list.forEach(function (a) { toast(a, pendingSound); notify(a); });
      if (pendingSound) {
        var replay = function () { playSound(false); };
        document.addEventListener('pointerdown', replay, { once: true, passive: true });
        document.addEventListener('keydown', replay, { once: true, passive: true });
      }
    }, 220);
    if (page === 'alerts' && !skipReload) setTimeout(function () { location.reload(); }, 2000);
  }

  function requestNotifications() {
    if (!('Notification' in window)) return;
    Notification.requestPermission().then(refreshNotifButton);
  }
  function refreshNotifButton() {
    var btn = $('#notif-btn');
    if (!btn) return;
    btn.hidden = !('Notification' in window) || Notification.permission !== 'default';
  }

  // ------------------------------------------------------------ fence state
  var places = [];
  var last = null;
  var busy = false;

  function loadInside() {
    try { return new Set(JSON.parse(localStorage.getItem(LS_INSIDE) || '[]')); } catch (e) { return new Set(); }
  }
  function saveInside(set) {
    try { localStorage.setItem(LS_INSIDE, JSON.stringify(Array.from(set))); } catch (e) { /* ignore */ }
  }
  var inside = loadInside();

  function updateDistances(pos) {
    $$('.js-dist[data-lat]').forEach(function (el) {
      var d = distance(pos.lat, pos.lng, +el.dataset.lat, +el.dataset.lng);
      el.textContent = d <= +el.dataset.radius ? 'inside the zone now' : fmtDist(d) + ' away';
    });
  }

  function sendEvent(placeId, type) {
    return post('Alerts/Triggered', { placeId: placeId, event: type })
      .then(function (res) { showAlerts(res.alerts); })
      .catch(function (err) { console.warn('MemoPulse: could not send geofence event', err); });
  }

  async function onPosition(pos) {
    last = pos;
    window.dispatchEvent(new CustomEvent('mp:position', { detail: pos }));
    updateDistances(pos);

    if (busy || pos.accuracy > 150) return;   // ignore very poor fixes: they cause false enters
    busy = true;
    try {
      for (var i = 0; i < places.length; i++) {
        var p = places[i];
        var d = distance(pos.lat, pos.lng, p.lat, p.lng);
        var was = inside.has(p.id);
        if (d <= p.radiusM && !was) {
          inside.add(p.id); saveInside(inside);
          await sendEvent(p.id, 'enter');
        } else if (was && d > p.radiusM * 1.15) {   // 15% hysteresis so GPS jitter doesn't flip-flop
          inside.delete(p.id); saveInside(inside);
          await sendEvent(p.id, 'exit');
        }
      }
    } finally {
      busy = false;
    }
  }

  function startWatching() {
    if (!('geolocation' in navigator)) return;
    navigator.geolocation.watchPosition(
      function (p) { onPosition({ lat: p.coords.latitude, lng: p.coords.longitude, accuracy: p.coords.accuracy }); },
      function (err) { console.warn('MemoPulse: location unavailable', err.message); },
      { enableHighAccuracy: true, maximumAge: 10000, timeout: 30000 }
    );
  }

  function poll() {
    post('Alerts/Poll').then(function (res) { showAlerts(res.alerts); }).catch(function () { /* offline: try again later */ });
  }

  // ------------------------------------------------------------ boot
  window.MemoPulse = {
    post: post,
    distance: distance,
    fmtDist: fmtDist,
    getPosition: function () { return last; },
    requestNotifications: requestNotifications,
    playSound: playSound
  };

  document.addEventListener('pointerdown', unlockAudio, { once: true, passive: true });
  document.addEventListener('keydown', unlockAudio, { once: true, passive: true });

  document.addEventListener('DOMContentLoaded', function () {
    var nb = $('#notif-btn');
    if (nb) nb.addEventListener('click', requestNotifications);
    refreshNotifButton();

    var testSoundBtn = $('#sound-test-btn');
    if (testSoundBtn) testSoundBtn.addEventListener('click', function () { playSound(true); });
    var muteBtn = $('#sound-mute-btn');
    if (muteBtn) muteBtn.addEventListener('click', function () { setMuted(!isMuted()); });
    refreshSoundButton();

    fetch(base + 'Places/Data')
      .then(function (r) { return r.json(); })
      .then(function (list) { places = list; startWatching(); })
      .catch(function () { /* no places yet */ });

    var justFiredEl = $('#just-fired');
    if (justFiredEl) {
      try {
        var jf = JSON.parse(justFiredEl.textContent || '[]');
        if (jf && jf.length) showAlerts(jf, true);
      } catch (e) { /* ignore */ }
    }

    poll();
    setInterval(poll, 10000);
    document.addEventListener('visibilitychange', function () {
      if (!document.hidden) poll();
    });
  });
})();
