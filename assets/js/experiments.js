(() => {
  const experiments = {
    edits(panel, report) {
      const guard = panel.querySelector('input');
      const record = panel.querySelector('[data-record]');
      const tabs = panel.querySelectorAll('.edit-pair button');
      let version;
      function reset() {
        version = 7;
        tabs.forEach(tab => { tab.disabled = false; });
        record.textContent = 'Draft · 7';
        report('Both tabs loaded revision 7. Save either one first.');
      }
      tabs.forEach(tab => tab.addEventListener('click', () => {
        tab.disabled = true;
        if (guard.checked && version !== 7) {
          report('Conflict. The second tab expected 7, but the row is at 8. Its edit stays unsaved.');
          return;
        }
        version++;
        record.textContent = tab.value + ' · ' + version;
        report(version === 8 ? 'Saved. The other tab still has revision 7.'
          : 'Both saves succeeded. The second tab just replaced the first edit.');
      }));
      panel.querySelector('.again').addEventListener('click', reset);
      guard.addEventListener('change', reset);
      reset();
    },
    drafts(panel, report) {
      function read() {
        const via = panel.querySelector('#arrival').value;
        const closed = panel.querySelector('#existing').value === 'closed';
        if (via === 'direct') report('Resume the direct draft. Its key is the person and product.');
        else if (via === 'B') report('Start a new draft for B. A different invitation gets its own slot.');
        else report(closed ? 'Start a new draft for A. The closed row stays in history.'
          : 'Resume A. Both draft and review count as open for this invitation.');
      }
      panel.addEventListener('change', read);
      read();
    },
    jobs(panel, report) {
      const ticket = panel.querySelector('select');
      const advice = {
        scheduled: ['wait', 'A retry is already scheduled. Check again after it has had time to run.'],
        succeeded: ['inspect', 'Reconcile the result with the request. Queue success alone doesn’t justify a second call.'],
        unknown: ['inspect', 'The storage read failed. Restore visibility before assuming the job is gone.'],
        failed: ['claim', 'This read is repeatable and has no retry left. Claim it atomically before dispatching.']
      };
      const buttons = panel.querySelectorAll('button');
      ticket.addEventListener('change', () => {
        buttons.forEach(b => b.removeAttribute('aria-pressed'));
        report('What would you do with this ticket?');
      });
      buttons.forEach(button => button.addEventListener('click', () => {
        const [action, reason] = advice[ticket.value];
        buttons.forEach(b => b.setAttribute('aria-pressed', String(b === button)));
        report((action === button.value ? 'That’s my choice. ' : 'I’d choose a different action. ') + reason);
      }));
    },
    replay(panel, report) {
      function compare() {
        const c = Number(panel.querySelector('#ledger-rev').value);
        const b = Number(panel.querySelector('#file-rev').value);
        const delta = 800 - b + c - 500;
        report((delta > 0 ? '+' : '') + delta + ' cents. ' +
          (b ? '' : 'B is missing from the file. ') +
          (c === 500 ? '' : 'C differs by 100 cents. ') +
          (b && c === 500 ? 'All three payments match.' : ''));
      }
      panel.addEventListener('change', compare);
      compare();
    }
  };

  document.querySelectorAll('[data-lab]').forEach(panel => {
    const output = panel.querySelector('output');
    experiments[panel.dataset.lab](panel, text => { output.textContent = text; });
    panel.hidden = false;
  });
})();
