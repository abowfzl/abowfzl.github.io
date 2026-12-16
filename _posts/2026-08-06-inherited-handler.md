---
title: "The wrong Spring handler returned the right 400"
date: 2026-08-06 09:40:00 +0330
permalink: /writing/inherited-handler/
categories: [Engineering]
tags: [Java, Spring MVC, Testing]
topic: "Java · Spring MVC"
excerpt: "The status assertion stayed green after a new advice class took over. A MockMvc experiment shows what the superclass quietly brought along."
header:
  teaser: /assets/images/notes/advice.jpg
---

Here’s the entire change I want you to look at:

```diff
-class StorageErrors extends ResponseEntityExceptionHandler {
+class StorageErrors {
```

Why would removing a superclass from a storage exception handler change the response to a missing query parameter?

When I worked on exception handling at Bajet, I changed the order of two Spring advice beans. The next change removed an inheritance relationship. It’s the second edit that’s easy to miss in a review. To see why it matters, all we need is a report endpoint and a made-up duplicate exception.

## Start with a green test

Our report endpoint takes a required page number. A missing page should return 400. For this experiment I’ll put a marker in a response header so we can see which handler replied.

```java
@RestControllerAdvice
@Order(20)
class ApiErrors {
    @ExceptionHandler(MissingServletRequestParameterException.class)
    ResponseEntity<Void> missing() {
        return ResponseEntity.badRequest()
            .header("X-Rule", "required").build();
    }
}
```

A second advice bean handles a duplicate report. It gets an earlier position in the chain because it owns a narrow domain error.

```java
@RestControllerAdvice
@Order(10)
class StorageErrors extends ResponseEntityExceptionHandler {
    @ExceptionHandler(Duplicate.class)
    ResponseEntity<Void> duplicate() {
        return ResponseEntity.status(409)
            .header("X-Rule", "duplicate").build();
    }
}
```

Call `GET /report` without `page`. No controller body runs, so the duplicate check couldn’t have fired. This passes:

```java
mvc.perform(get("/report")).andExpect(status().isBadRequest());
```

Now add the assertion I wish I’d started with:

```java
.andExpect(header().string("X-Rule", "required"));
```

It fails. The response has already been handled by the advice we wrote for storage.

{% include plate.html src="resolution.svg" alt="The resolver first visits advice with order 10. With the inherited handler, resolution stops there. Without it, the missing parameter reaches the advice at order 20." caption="The order of the beans stayed the same in both runs. The set of exceptions the first bean could handle changed." %}

## Read the annotation one level up

Open [ResponseEntityExceptionHandler](https://docs.spring.io/spring-framework/docs/current/javadoc-api/org/springframework/web/servlet/mvc/method/annotation/ResponseEntityExceptionHandler.html) and look at the exceptions listed on `handleException`. Missing request parameters are already covered. The subclass participates in that mapping even though there’s no mention of query parameters in the code we wrote.

For this request, with no controller-local handler, Spring MVC checks applicable advice beans in order. Smaller order values come first. Once an advice has a matching method, the next advice doesn’t get a vote. Spring doesn’t collect every method from every bean and then elect the most specific one across the whole application.

That last detail matters when a higher-priority advice matches a nested cause and a lower-priority one matches the root exception. The [ControllerAdvice contract](https://docs.spring.io/spring-framework/docs/current/javadoc-api/org/springframework/web/bind/annotation/ControllerAdvice.html) explicitly calls out this precedence.

## What changed in the second run?

I kept the same order and the same duplicate handler, and removed the inheritance. Here’s the output from two runs of the standalone MockMvc fixture. The test overrides the response factory on the wide advice to mark inherited responses, without requiring a JSON converter.

```text
TooWide: missing=400 rule=inherited; duplicate=409 rule=duplicate
Narrow:  missing=400 rule=required;  duplicate=409 rule=duplicate
```

The two 409s matter. I don’t want to fix one endpoint by accidentally unplugging the handler that was supposed to be there.

Swapping the order can make this example pass too. I’d rather keep routine MVC failures in one place and give a storage-specific advice only the mappings it needs. If an advice belongs to just one part of an application, another option is to scope it to a marker annotation or a set of controller types.

## A test I’d keep

[Download AdviceOrder.java]({{ '/assets/examples/AdviceOrder.java' | relative_url }}){: download="AdviceOrder.java" } or use [the ready-to-run Java project]({{ '/workbench/' | relative_url }}#java). I ran the fixture on Java 21 with Spring MVC and spring-test 7.0.2. It creates two dispatchers in memory and checks four responses.

In the real application I’d replace `X-Rule` with the error code or problem type clients depend on. Then I’d run the same requests against the application context so the test sees every advice bean that ships. A standalone test is wonderfully precise about the beans you register. It knows absolutely nothing about the one you forgot.
