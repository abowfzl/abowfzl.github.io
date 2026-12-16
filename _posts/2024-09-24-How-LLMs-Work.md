---
title: "How a language model finishes a sentence"
categories: [AI]
tags: [AI, LLMs, Large Language Models, NLP, Data Science, Machine Learning, Deep Learning]
topic: "Language models"
last_modified_at: 2026-12-16 10:00:00 +0330
excerpt: "Ask a model to finish a sentence about a train. Then ask it for tomorrow’s departure time. The difference matters when you’re building a travel planner."
header:
  teaser: /assets/images/notes/talk.jpg
---

Complete this sentence: *The train leaves from …*

Maybe you thought of a city. Maybe you were about to write “platform four.” Now try again after reading this line: *I’ve bought my ticket, but I can’t find the right platform.*

A few extra words have changed which ending feels natural. That’s a useful place to start if you want to understand how a language model writes an answer.

## A choice, repeated

The model first breaks the text into **tokens**. A token can be a whole word, part of a word, punctuation or a piece of whitespace. The same phrase in Persian and English can take quite different numbers of tokens.

For a model that generates text from left to right, the next step is a set of scores, one for each possible next token. A function called *softmax* turns those scores into probabilities.

{% include plate.html src="next-token.svg" alt="Made-up next-token choices: the 46 percent, Tehran 31 percent, platform 14 percent, other tokens 9 percent." caption="Illustrative numbers. I’m treating each label as one token to keep the picture simple. These aren’t measurements from ChatGPT." %}

Suppose the model chooses “platform.” It adds that to the text and makes another prediction. A number might look more likely now. Choosing “Tehran” instead could send the rest of the sentence in a different direction.

Picking the highest score every time is one strategy. Sampling from the distribution is another. Lowering the temperature gives more weight to the higher scores. It doesn’t check a railway timetable.

## Where the scores come from

During training, a model sees examples where the next token is already known. If the training text says “platform four” and the model gives “four” a very low probability, that prediction incurs a large loss. The training algorithm adjusts the model’s parameters to reduce that loss over many examples.

A transformer represents each token as a list of numbers. Within a layer, **attention** lets a position draw on information from other positions it can see. Consider the word “bank” after “river” and after “savings.” Even if the token starts with the same representation, its context can change what later layers do with it.

Instruction tuning gives the model examples of how to respond to requests. That’s part of why a chat assistant is more likely to answer your question than to write the next question in an imaginary interview.

## A travel planner needs another source

At the University of Qom’s Smart Software Lab, I worked on [Travel Adviser](https://github.com/abowfzl/Travel-Adviser), a trip planner in Persian. We used Neo4j to represent travel data. The distinction between a plausible sentence and a supported recommendation becomes very concrete when someone has a train to catch.

Consider this request: “I’m in Tehran. Can I get to Qom by nine tomorrow morning?”

Here’s how I’d test a planner that has access to a timetable:

1. Give it a timetable with one qualifying train. Check that the answer cites that service and gives its **arrival** time.
2. Remove that train and repeat the same question. The old answer should disappear.
3. Disconnect the timetable. “I can’t check the schedule” and “There are no trains” are different answers.

The third case is my favorite. You can learn a lot about a system by taking a fact away and seeing whether it keeps saying it.

*Further reading: [Attention Is All You Need](https://arxiv.org/abs/1706.03762). The original version of this post was inspired by Andreas Stöffelbauer’s [How Large Language Models Work](https://medium.com/data-science-at-microsoft/how-large-language-models-work-91c362f5b78f).*
