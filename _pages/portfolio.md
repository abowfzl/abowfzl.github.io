---
title: "Selected projects"
layout: single
permalink: /portfolio/
classes: field-notes
breadcrumbs: false
description: "Open projects by Abolfazl Moslemian: program repair, data processing in C#, Persian travel recommendations and weather data in .NET."
---

For a full project, start here. If you’d rather run a single test or try a bug in your browser, visit the [workbench]({{ '/workbench/' | relative_url }}).

## ChunkIt
*Parsing large files in C#*

I wrote two readers for a file of transactions and compared their running times. The faster one had a problem: it sometimes missed rows. Move the cut between two readers in [the interactive example]({% post_url 2025-04-29-where-a-line-belongs %}) to see how an entire record can disappear.

[Source and benchmark](https://github.com/abowfzl/ChunkIt)

## ErrorLens
*Software repair in Python*

My research prototype collects context around an exception, retrieves similar failures and asks a language model for a patch. The part I’m most interested in is what happens next. [This exercise]({% post_url 2025-11-18-when-a-patch-passes %}) shows where a syntax check runs out of answers.

[Source and architecture](https://github.com/abowfzl/ErrorLens)

## Travel Adviser
*Persian trip planning with Neo4j and LangChain*

At the Smart Software Lab we worked on turning a conversation in Persian into a travel recommendation. The project brings together a graph of travel data, a Python API and a chat interface. I worked on the recommendations and experimented with GPT4All and ChatGPT.

[Explore Travel Adviser](https://github.com/abowfzl/Travel-Adviser)

## Weather Data Service
*ASP.NET Core and SQL Server*

What should a weather endpoint return if its upstream provider goes offline? This small service asks Open-Meteo for hourly temperatures and can fall back to the last data saved in SQL Server. A useful test is to disconnect the provider twice: once with a warm cache and once with an empty database.

[View the service](https://github.com/abowfzl/WeatherDataService) · [Tell a gateway timeout from a cancelled request]({% post_url 2026-02-26-no-response %})

## More .NET projects

- [Pigeon](https://github.com/abowfzl/Pigeon) crawls news sites. I used the Apriori algorithm to look for patterns in the collected data.
- [Sparrow](https://github.com/abowfzl/Sparrow.Api) separates reads and writes into different handlers with MediatR.
- [Balancer](https://github.com/abowfzl/Balancer) is an accounts and transactions API. I kept its business rules separate from persistence so I could test them without a database.

## Short answers

Some problems fit better in a Stack Overflow reply. Here are three I’ve answered in C#: [a cell address versus an Excel range](https://stackoverflow.com/a/72141867), [circular references between entities](https://stackoverflow.com/a/78657917) and [cropping an image](https://stackoverflow.com/a/78657948).
