---
layout: single
title: "Why you can read this post but can’t search for it"
categories: [Me]
tags: [Jekyll]
topic: "Jekyll"
search: false
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "One line of front matter keeps this page out of my site’s search results. Here’s how to check exactly what it does."
header:
  teaser: /assets/images/notes/search.jpg
---

Try searching this site for **apricot sundial**. I picked those two words because there’s very little chance I’ll put them together in a post about C#.

You’re looking at the page that contains them, but the search box shouldn’t find it. Here’s the line I put between the two sets of dashes at the top of the Markdown file:

```yaml
search: false
```

This site uses [Minimal Mistakes with Lunr](https://mmistakes.github.io/minimal-mistakes/docs/configuration/#site-search). When Jekyll builds the site, the theme writes a list of searchable documents. That list skips this post.

{% include plate.html src="search-index.svg" alt="The direct link and archive still work for both posts. Only the normal post appears in Lunr." caption="The archive and the search index are built separately." %}

## Check the index, not just the box

If the search box returns nothing, it might also be broken. Try a word you know appears in another post, such as *HashSet*. Then open the generated [search data]({{ '/assets/js/lunr/lunr-store.js' | relative_url }}) and look for the unusual phrase. That tells you whether the text ever reached the browser’s search index.

The URL still works, the [archive]({{ '/year-archive/' | relative_url }}) still lists the post, and an external search engine can still find it. I’d use this setting for a page that would clutter the results. For a private draft, I’d leave it out of the public build entirely.
