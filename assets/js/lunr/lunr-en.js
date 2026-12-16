// Minimal Mistakes supplies Lunr and the generated document store.
(() => {
  const box = document.querySelector('#search');
  const results = document.querySelector('#results');
  if (!box || !results) return;

  const normalize = value => value.toLowerCase().replace(/c#/g, 'csharp')
    .replace(/\.net\b/g, 'dotnet').replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
  const documents = store.map((item, id) => ({
    ...item, id,
    excerpt: item.excerpt.replace(/&lt;/g, '<').replace(/&gt;/g, '>')
      .replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&')
      .replace(/\s+/g, ' ').trim()
  }));
  const index = lunr(function () {
    this.ref('id');
    this.field('title', { boost: 6 });
    this.field('tags', { boost: 3 });
    this.field('body');
    for (const doc of documents) {
      this.add({ id: doc.id, title: normalize(doc.title),
        tags: normalize((doc.tags || []).join(' ')), body: normalize(doc.excerpt) });
    }
  });

  function render() {
    const query = normalize(box.value);
    results.replaceChildren();
    if (!query) return;
    const words = query.split(' ').slice(0, 12);
    const matches = index.query(q => {
      for (const word of words) {
        q.term(word, { boost: 10 });
        if (word.length >= 2) q.term(word, { usePipeline: false, wildcard: lunr.Query.wildcard.TRAILING });
      }
    });
    const status = document.createElement('p');
    status.className = 'results__found';
    status.textContent = matches.length === 0 ? 'No matches. Try a topic like Java, C# or testing.'
      : matches.length === 1 ? '1 result' : matches.length + ' results';
    results.append(status);
    for (const { ref } of matches) {
      const doc = documents[ref];
      const link = document.createElement('a');
      link.href = doc.url;
      if (doc.teaser) {
        const image = document.createElement('img');
        image.src = doc.teaser;
        image.alt = '';
        image.loading = 'lazy';
        link.append(image);
      }
      const text = document.createElement('span');
      const heading = document.createElement('strong');
      heading.textContent = doc.title;
      const preview = document.createElement('span');
      preview.textContent = doc.excerpt.length > 130
        ? doc.excerpt.slice(0, 130).replace(/\s+\S*$/, '') + '…' : doc.excerpt;
      text.append(heading, preview);
      link.append(text);
      results.append(link);
    }
  }
  results.setAttribute('aria-live', 'polite');
  box.addEventListener('input', render);
  box.addEventListener('keydown', event => {
    if (event.key === 'Enter' && !event.isComposing) {
      event.preventDefault();
      results.querySelector('a')?.click();
    }
  });
})();
