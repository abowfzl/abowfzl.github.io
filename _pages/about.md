---
permalink: /about/
layout: single
title: "About me"
author_profile: true
breadcrumbs: false
classes: field-notes
description: "Abolfazl Moslemian is a software engineer and technical team lead at Bajet in Tehran. He studies automated program repair at Shahid Beheshti University."
---

I’m **{{ site.author.name }}** (<bdi lang="fa" dir="rtl">{{ site.author.native_name }}</bdi>), a software engineer and technical team lead at Bajet in Tehran. On [GitHub](https://github.com/{{ site.github_username }}) I go by **{{ site.github_username }}**.

One of the first concurrency problems I worked on was a very ordinary shopping problem. Two people want the last item in stock. Which one gets it?

At MooTanRoo I worked on the SQL behind stock updates, the checkout page and the code that estimated when an order would arrive. A delivery date had to account for holidays and the hours a warehouse could actually receive a package. I still like that kind of work: finding the rule that a perfectly reasonable first version of the code missed.

## What happens if I close the app?

At Exbito I moved APIs from Python to .NET and turned scheduled scripts into background services. In May 2025 I joined Simotech to work on **Bajet**, a digital banking app. I’ve built parts of the web interface for managing signed-in devices, worked on payment recovery and helped customers get from a loan offer to a signed contract.

A question I like to ask in a design review is, *What will the customer see if the app closes right here?* For a loan application, the answer might be a draft they can resume. For a payment, the bank might already have accepted the transfer. Sending the same request again is a very different decision. I’ve written about [what happens when two requests try to start the same draft]({% post_url 2026-12-09-one-open-draft %}).

Part of that work happens a long way from the screen. I helped build a shared .NET framework for 40 services. A small decision there, like [what a timeout looks like]({% post_url 2026-02-26-no-response %}), affects how other engineers investigate a failure.

I took on the technical lead role in September 2025. I still write code, and I work with product, design, engineering and QA to agree on the awkward cases before we ship. Suppose a customer has paid for an identity check, but the provider takes too long to reply. What should the next attempt cost? The answer belongs in the screen copy as much as it does in the tests.

## A year in the lab

I studied computer engineering at the University of Qom. After leaving Exbito in October 2023, I took a break from industry and joined the university’s Smart Software Lab. There I worked with graduate students on machine learning, language models and image processing. Our [Travel Adviser](https://github.com/abowfzl/Travel-Adviser) project used a graph of travel data to help people plan a trip in Persian. I also completed Neo4j’s *Neo4j & LLM Fundamentals* course.

In September 2024 I started my master’s in computer science at Shahid Beheshti University, with a focus on data mining. My research asks whether a language model can use earlier failures to suggest a repair. Two services can log the same timeout even if one request never arrived and the other completed. How do you tell when the old fix would make things worse?

I’ve been exploring that question in [ErrorLens]({{ '/portfolio/' | relative_url }}#errorlens). One surprisingly useful exercise was to write [three fixes for the same exception]({% post_url 2025-11-18-when-a-patch-passes %}) and ask which ones a reviewer should reject.

## CV and contact
{: #cv }

For engineering roles, start with the first CV. For university applications and research collaborations, the two-page academic CV is the shortest introduction.

<ul class="cv-list">
{% for cv in site.data.cvs %}
  <li>
    <a class="cv-link" href="{{ cv.path | relative_url }}" type="application/pdf">
      <strong>{{ cv.title | escape }}</strong>
      <span>PDF · {{ cv.pages }} pages</span>
      <small>{{ cv.description | escape }}</small>
    </a>
  </li>
{% endfor %}
</ul>

You can [email me](mailto:{{ site.email }}) or find me on [LinkedIn](https://www.linkedin.com/in/abowfzl). If you’ve had to decide when a service should stop retrying and ask a person for help, I’d love to hear how you made that call.
