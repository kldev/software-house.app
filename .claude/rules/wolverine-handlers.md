# Wolverine handlers: the rules, and where the inspection is wrong

Wolverine finds handlers by naming convention and calls them from code it generates. The JetBrains inspection sees
neither, so some of its suggestions break the host - often only at runtime. **In the cases below the rule wins over the
inspection.** Silence the suggestion with a reason; never "fix" it.

## Shape of a handler

```csharp
// Application/<UseCase>/RenameProjectHandler.cs - the command record sits next to it in RenameProject.cs
public static class RenameProjectHandler
{
    [AggregateHandler]
    public static (ProjectRenamed, Wolverine.Marten.Events) Handle(RenameProject command, Project? project, IClock clock)
    {
        ...
        return (@event, [@event]);
    }
}
```

- `public static class <UseCase>Handler` with a `public static` `Handle` or `HandleAsync`. One handler, one
  `*Handler.cs` file. No `IRequestHandler`-style interface.
- Dependencies are method parameters: `IDocumentSession`, ports, `IClock`, `CancellationToken`.
- The handler returns its event; the endpoint calls `bus.InvokeAsync<TEvent>(command)`. No `SaveChangesAsync`: the
  transaction policy commits the session and the outbox together.
- Under `[AggregateHandler]` return the event twice, `(@event, [@event])`: the first is the reply, the second
  (`Wolverine.Marten.Events`) is appended. An event returned alone is only appended, and the caller gets no reply.
- Anything else to send goes into `OutgoingMessages` in the returned tuple. Do not inject `IMessageBus` to publish.
  Under `InvokeAsync<T>` the returned `T` is the reply and is **not** sent on to other handlers.

## What a handler does not repeat

The author, the organization check and other people's data are resolved the same way everywhere:

- **The author comes from the token.** The endpoint takes `AppUserAuthenticated` and puts its `User` (`UserRef`) and
  `OrganizationId` into the command. A handler never loads the caller and never checks that the organization exists.
- **The tenant wall is the first line** of a handler that changes something existing:
  `OrganizationAccess.Found(project, command.OrganizationId, "Project", command.ProjectId)` from `SharedKernel`. Missing
  and belonging to another organization are the same `NotFoundException` (404); a 403 would confirm that the id exists.
  Declare the aggregate nullable (`Project? project`): Wolverine calls the handler with null when there is no stream.
- **Another person named in the request**: `OrganizationAccess.UserAsync(users, id, command.OrganizationId, ct)`. Never
  the port's `GetUserAsync` without an organization: it returns anybody.
- **What only one module needs** goes into its own `<Module>Access`, a `public static class` in `Application/`: a client
  or project from the request (snapshot port with the `OrganizationId`, `null` becomes a `NotFoundException`), and
  whether this person may do it (owner of the opportunity or a manager, otherwise 403).

Both are static on purpose: nothing to register, and the handler's parameters still show which ports it uses. They read
and refuse; they never write. Do not add an `I<Module>Service` for this: such a service is copied into every module and
ends up holding use cases.

## Do not follow the inspection here

| It suggests | Why not | Instead |
|---|---|---|
| class or `Handle` "is never used" | only generated code calls it | off for `*Handler.cs` in `.editorconfig` |
| parameter `project` "is never used" in an `[AggregateHandler]` | its type names the stream; without it code generation fails | keep it, with `// ReSharper disable once UnusedParameter.Global - Wolverine loads the stream through it` |
| `ProjectId` of a command "is never accessed" | Wolverine finds the stream by `Id` or `<Aggregate>Id`; without it code generation fails | off for the modules; keep the name |
| setter "can be made private", property "get-only" on aggregates, projections, documents and sagas | Marten writes the value but cannot read it back: it is **silently lost** | public `set` or `init`; off for those folders |
| parameter of `Apply(SomeEvent @event)` "is never used" | Marten picks `Apply` by the parameter's type | name it `_`; do not remove it |

## Traps the inspection does not report

- **The name decides.** `public static class RenameProject` with a `Handle` method is never found, and the host starts
  without a word. The only hint: the inspection still lists it under "Not used yet", because the exception covers just
  `*Handler.cs`. "Never used" on a class with a `Handle` method means a wrong name, not dead code.
- **The reverse too:** any public class in a module named `*Handler` with a `Handle` method becomes a message handler.
  Name other classes differently.
- **`Validate` and `Before` (also `...Async`) on a handler class are middleware**: Wolverine calls them before `Handle`.
  Name your own helper differently, e.g. `CheckValues`.
- **A handler's dependencies are built by generated code in another assembly.** Both of these throw
  `InvalidServiceLocationException` on the first message, while the build is green:
  - an `internal` implementation: make it `public`, with a comment saying why;
  - a scoped or transient factory lambda, which includes the typed `AddHttpClient<IX, X>()`: register the concrete type,
    and take `IHttpClientFactory` with a named client. A singleton lambda is fine.
- **Several handler classes for one message run separately**, each with its own transaction and local queue.
- **A message that continues a saga** needs `[property: SagaIdentity]` on its id, unless the property is named `Id`.

A handler that is not public fails the build (`WOLV0001`); do not suppress it.

## Check after adding or changing a handler or its dependencies

```bash
dotnet run --project src/sales-service/SoftHouse.Sales.Api -- codegen preview        # or SoftHouse.Operations.Api
```

It must exit with 0 **and** print a class for the new handler. A missing class means Wolverine did not find it. It opens
no connection.
