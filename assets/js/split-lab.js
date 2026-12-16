(() => {
  const cut = document.querySelector('#cut');
  if (!cut) return;
  const bytes = document.querySelectorAll('.byte-strip span');
  const rows = ['A', 'B', 'C'];
  const list = (items) => items.join(', ') || 'no rows';
  function draw() {
    const n = Number(cut.value);
    const first = Math.ceil(n / 2);
    const skipped = n < bytes.length && n % 2 === 0;
    document.querySelector('#offset').textContent = n;
    bytes.forEach((byte, i) => byte.classList.toggle('left-reader', i < n));
    document.querySelector('#outcome').textContent =
      'Left reads ' + list(rows.slice(0, first)) + '. Right reads ' +
      list(rows.slice(first)) + '. ' + (skipped
        ? 'Discarding the first line on the right would lose ' + rows[first] + '.'
        : n === bytes.length
          ? 'The cut is at the end of the file.'
          : 'The left reader finishes the row by reading the next line feed.');
  }
  cut.addEventListener('input', draw);
  draw();
})();
