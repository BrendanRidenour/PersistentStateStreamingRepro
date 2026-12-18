# [PersistentState] restores a stale value when a streamed response is followed by another before the runtime starts

Repro for a dotnet/aspnetcore issue: in an app with global interactivity, a streamed response leaves its `[PersistentState]` values in the page, and they stay there when a later response arrives before the WebAssembly runtime starts. The runtime then restores the older values. In this repro, two enhanced form posts on a page with `[StreamRendering]` each write a value, and the runtime restores the first one. The same form on a page without `[StreamRendering]` restores the second.

The first commit is the unmodified `dotnet new blazor -int WebAssembly -ai --no-https -n Repro` output. The second commit adds `Repro.Client/Pages/StateForm.razor`, the `/streamed` and `/not-streamed` pages, two nav links, a 15 second hold in `Repro/Program.cs` on the WebAssembly native runtime file, and this README.

## Run

```
cd Repro
dotnet run
```

Open http://localhost:5180/streamed. The page shows `Renderer: Static, interactive: False` and `Value: (none)` above one enhanced `EditForm`. Its only button sets the component's `[PersistentState] string? Value` property to `post N`, where N counts the posts the server has handled since it started. `Program.cs` holds the WebAssembly native runtime file for 15 seconds so the form can be posted twice before the runtime starts.

## Steps

1. Press Set value within 15 seconds of the page loading. The enhanced POST completes and the page shows `Value: post 1`, still `Renderer: Static`.
2. Press Set value again before the hold ends. The page shows `Value: post 2`.
3. Wait for the hold to end. The first line changes to `Renderer: WebAssembly, interactive: True` and the value line goes back to `Value: post 1`.
4. Open http://localhost:5180/not-streamed and repeat. The only difference is that this page has no `@attribute [StreamRendering]`. The two presses show `Value: post 3` and `Value: post 4`, and the value line still shows `Value: post 4` after the first line changes to `Renderer: WebAssembly, interactive: True`.

If the hold ends before the second press, reload the page and try again. Every page load is held, and the post numbers keep counting up.

The browser's DOM inspector shows the cause. After step 2 the end of `<body>` holds two `<!--Blazor-WebAssembly-Component-State:...-->` comments, one for each post. After step 3 the second one is still there, unread.

Pressing Set value only once on `/streamed` and waiting keeps the value, which is correct.

One post followed by a navigation shows the same problem. Reload `/streamed`, press Set value once, then click Streamed in the menu before the hold ends. The link loads the page again, so it shows `Value: (none)`. When the runtime starts, the value line changes to the value the post wrote.

## Expected

The runtime restores the value the latest post wrote, as it does on `/not-streamed`, so the page keeps `Value: post 2` when it turns interactive. After one post and the menu link, the page keeps `Value: (none)`.

## Cause

A streamed response writes its persisted-state comment after the last streaming update, and `blazor.web.js` appends that comment to the end of `<body>`. A response that is not streamed carries the comment after `</html>`, and merging the next response into the page replaces it.

In an app with global interactivity, `<Routes @rendermode="InteractiveWebAssembly" />` sits directly under `<body>`. For the parent of an interactive root component, `blazor.web.js` keeps its own list of child nodes, and persisted-state comments are never in that list. Merging the next response walks that list for `<body>`, so the earlier comment is never removed. Each streamed response adds another comment, and when the runtime starts it reads the first one in document order, which is the oldest.

The same comments accumulate with `InteractiveServer`. Today dotnet/aspnetcore#71210 hides the effect, because the circuit shows `Value: (none)` after any post made before it connects. With the fix in dotnet/aspnetcore#71211 the circuit restores the first post's value in the same way.
