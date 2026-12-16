
(function () {
  'use strict';

  
  document.addEventListener('click', function (e) {
    var t = e.target.closest('[data-toggle-snooze]');
    if (!t) return;
    var card = t.closest('.alert-card');
    var panel = card && card.querySelector('.snooze-panel');
    if (panel) panel.hidden = !panel.hidden;
  });

  
  document.addEventListener('submit', function (e) {
    var msg = e.target.getAttribute && e.target.getAttribute('data-confirm');
    if (msg && !window.confirm(msg)) e.preventDefault();
  });

  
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

  
})();
