---
layout: single
title: "What did I do with those three hours?"
categories: [Goal]
tags: [life]
topic: "Work habits"
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "An activity log can tell me how long I had Visual Studio open. One sentence at the end of a session tells me something more useful."
header:
  teaser: /assets/images/notes/time.jpg
---

I can sit down to fix one small thing in Visual Studio, look up and discover it’s dark outside. That’s what got me interested in [RescueTime](https://www.rescuetime.com/). I wanted to know where the afternoon went.

A weekly breakdown by app is a surprisingly good memory aid. I can see a stretch in the editor, a detour through Stack Overflow and a much longer visit to Telegram than I’d have guessed.

The part I’d take with a pinch of salt is the productivity score.

{% include plate.html src="time-blocks.svg" alt="Two equal thirty-minute bars: one spent fixing a test and one rereading a file." caption="An illustration, not my activity data. The editor was in focus for the same amount of time in both sessions." %}

## The conversation that saved the afternoon

Suppose I spend an hour trying to reproduce a checkout bug. A five-minute conversation with a teammate finally tells me it only happens on a holiday. If the editor counts as productive time and chat counts as a distraction, the score has the story backwards.

Here’s a small experiment to try for a week. At the end of one session each day, finish this sentence:

> I started out thinking … Now I know …

For the checkout example, I’d write: “I thought the delivery date depended on stock. Now I know the warehouse calendar can move it by a day.”

On Friday, compare those five lines with the activity report. I’d look for one thing to change next week. In this example I’d ask for the failing order date before I opened the debugger.

One practical caution: window titles and URLs can contain customer or project names. Check what the tracker collects and what your employer permits before enabling it on a work machine.
