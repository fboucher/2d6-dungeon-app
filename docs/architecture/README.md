# Architecture diagrams

Mermaid diagrams of the 2d6 Dungeon App, drawn from the code on `v-next` (December 2026). GitHub renders them in place. To edit one, change the text and check it in the [Mermaid Live Editor](https://mermaid.live) or in a Markdown preview that supports Mermaid.

The reasons behind the design are in the ADRs: [0001 offline data storage](../adr/0001-offline-data-storage.md) and [0002 shared UI library](../adr/0002-shared-ui-library.md).

| Diagram | What it answers |
|---|---|
| [Solution architecture](solution-architecture.md) | Which projects exist, what references what, and how the two apps run. |
| [Web architecture](web-architecture.md) | How a page in the browser reaches MySQL, and how Aspire and Docker Compose wire the services. |
| [Shared between web and mobile](shared-web-mobile.md) | What both apps share, and what each host must supply. |
| [Game data and saves](game-data-and-saves.md) | Where game content comes from, how saves are stored, and how a save file moves between apps. |
| [Exploring a room](exploring-a-room.md) | What happens when the player picks a door, and the steps of the New Room wizard. |
| [Build and release](build-and-release.md) | Which GitHub Actions workflows run when, and what they publish. |

Keep a diagram in the same pull request as the code change that makes it wrong.
