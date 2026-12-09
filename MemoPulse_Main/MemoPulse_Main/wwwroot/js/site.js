// Small UI helpers shared by every page.
(function () {
  'use strict';

  // Snooze panel toggle on the Alerts page
  document.addEventListener('click', function (e) {
    var t = e.target.closest('[data-toggle-snooze]');
    if (!t) return;
    var card = t.closest('.alert-card');
    var panel = card && card.querySelector('.snooze-panel');
    if (panel) panel.hidden = !panel.hidden;
  });

  // <form data-confirm="Are you sure?">
  document.addEventListener('submit', function (e) {
    var msg = e.target.getAttribute && e.target.getAttribute('data-confirm');
    if (msg && !window.confirm(msg)) e.preventDefault();
  });

  // Switch button that flips a hidden field and submits its form (Smart page)
  document.addEventListener('click', function (e) {
    var sw = e.target.closest('[data-switch-for]');
    if (!sw) return;
    var input = document.getElementById(sw.dataset.switchFor);
    var on = !sw.classList.contains('on');
    sw.classList.toggle('on', on);
    sw.setAttribute('aria-checked', on ? 'true' : 'false');
    input.value = on ? 'true' : 'false';
    var form = document.getElementById(sw.dataset.submit);
    if (form) form.submit();
  });

  // Radius / generic .chip-btn groups are handled by their own page scripts.
})();
