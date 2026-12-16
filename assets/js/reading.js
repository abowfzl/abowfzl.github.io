(() => {
  function reflect(toggleSelector, panelSelector, isOpen) {
    const toggle = document.querySelector(toggleSelector);
    const panel = document.querySelector(panelSelector);
    if (!toggle || !panel) return;
    const update = () => toggle.setAttribute('aria-expanded', String(isOpen(panel)));
    update();
    new MutationObserver(update).observe(panel, { attributes: true, attributeFilter: ['class'] });
  }
  reflect('.greedy-nav__toggle', '#more-navigation', el => !el.classList.contains('hidden'));
  reflect('.search__toggle', '#search-panel', el => el.classList.contains('is--visible'));
  reflect('.author__urls-wrapper button', '.author__urls', el => el.classList.contains('is--visible'));

  document.addEventListener('keydown', event => {
    if (event.key !== 'Escape') return;
    for (const selector of ['.greedy-nav__toggle', '.author__urls-wrapper button']) {
      const button = document.querySelector(selector);
      if (button && button.getAttribute('aria-expanded') === 'true') {
        button.click();
        button.focus();
        return;
      }
    }
    const search = document.querySelector('.search__toggle');
    if (search?.getAttribute('aria-expanded') === 'true') search.focus();
  });
})();
