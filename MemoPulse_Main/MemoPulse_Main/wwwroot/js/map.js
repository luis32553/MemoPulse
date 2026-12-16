// Leaflet 2.0 maps, written from the Leaflet Quick Start (https://leafletjs.com/examples/quick-start/).
//
// Leaflet 2.0 is an ES module: the import map in _Layout.cshtml tells the browser where 'leaflet' lives,
// and this file is loaded with <script type="module">. Other scripts reach it through window.MPMap.
import { LeafletMap, TileLayer, Marker, Circle, CircleMarker, DivIcon, FeatureGroup } from 'leaflet';

const EMOJI = { Grocery: '🧺', Home: '🏠', Gym: '🏋️', Work: '💼', Other: '📍' };
const TILES = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png';
const ATTR = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>';
const DEFAULT_CENTER = [12.8797, 121.774];

function escapeHtml(s) {
  const d = document.createElement('div');
  d.textContent = s == null ? '' : s;
  return d.innerHTML;
}

/** The round emoji pin used for saved places. */
function pin(category) {
  return new DivIcon({
    className: '',
    html: '<div class="mp-pin">' + (EMOJI[category] || EMOJI.Other) + '</div>',
    iconSize: [40, 40],
    iconAnchor: [20, 20]
  });
}

function circleStyle() {
  return { color: '#1f4d3a', weight: 2, dashArray: '6 6', fillColor: '#1f4d3a', fillOpacity: 0.1 };
}

/** const map = new LeafletMap('id').setView([lat, lng], zoom);  + the OpenStreetMap tile layer. */
function create(elementId, center, zoom) {
  const map = new LeafletMap(elementId).setView(center || DEFAULT_CENTER, zoom === undefined ? 5 : zoom);
  new TileLayer(TILES, { maxZoom: 19, attribution: ATTR }).addTo(map);
  return map;
}

/** Helpers so other scripts never need to import Leaflet themselves. */
function marker(latlng, category, draggable) {
  return new Marker(latlng, { icon: pin(category), draggable: !!draggable });
}
function circle(latlng, radius) {
  return new Circle(latlng, Object.assign({ radius: radius }, circleStyle()));
}

/** Draws saved places (marker + popup + radius circle) and the user's position. */
function init(elementId, places, opts) {
  opts = opts || {};
  const map = create(elementId);
  let userMoved = false;
  map.on('dragstart', function () { userMoved = true; });

  const group = new FeatureGroup();
  (places || []).forEach(function (p) {
    circle([p.lat, p.lng], p.radiusM).addTo(group);
    marker([p.lat, p.lng], p.category)
      .bindPopup('<b>' + escapeHtml(p.name) + '</b><br>' + p.radiusM + ' m zone')
      .bindTooltip(p.name, { permanent: true, direction: 'bottom', offset: [0, 18], className: 'mp-label' })
      .addTo(group);
  });
  group.addTo(map);
  if (places && places.length) map.fitBounds(group.getBounds().pad(0.35), { maxZoom: 17 });

  let me = null;
  function draw(pos) {
    const ll = [pos.lat, pos.lng];
    if (!me) {
      me = new CircleMarker(ll, { radius: 8, color: '#fff', weight: 3, fillColor: '#1f4d3a', fillOpacity: 1 })
        .bindPopup('You are here')
        .addTo(map);
    } else {
      me.setLatLng(ll);
    }
    if ((!places || !places.length) && !userMoved) map.setView(ll, 15);
  }
  window.addEventListener('mp:position', function (e) { draw(e.detail); });
  const known = window.MemoPulse && window.MemoPulse.getPosition();
  if (known) draw(known);

  if (opts.locateButton) {
    // A plain button on top of the map (Leaflet 2.0 removed Control.extend, and we don't need a Control for this).
    const btn = document.createElement('div');
    btn.className = 'map-locate';
    btn.title = 'Centre on me';
    btn.textContent = '➤';
    btn.addEventListener('click', function (e) {
      e.stopPropagation();
      if (me) map.setView(me.getLatLng(), 16);
    });
    btn.addEventListener('dblclick', function (e) { e.stopPropagation(); });
    map.getContainer().appendChild(btn);
  }

  return { map: map, group: group };
}

window.MPMap = { init, create, pin, marker, circle, circleStyle, TILES, ATTR, EMOJI, DEFAULT_CENTER };
