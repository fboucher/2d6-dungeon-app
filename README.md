# 2d6 Dungeon App
<!-- ALL-CONTRIBUTORS-BADGE:START - Do not remove or modify this section -->
[![All Contributors](https://img.shields.io/badge/all_contributors-1-orange.svg?style=flat-square)](#contributors-)
<!-- ALL-CONTRIBUTORS-BADGE:END -->

![.NET](https://img.shields.io/badge/10.0-512BD4?logo=dotnet&logoColor=fff)   [![.NET](https://github.com/FBoucher/2d6-dungeon-app/actions/workflows/build-dotnet.yml/badge.svg)](https://github.com/FBoucher/2d6-dungeon-app/actions/workflows/build-dotnet.yml)  [![Publish Docker images](https://github.com/fboucher/2d6-dungeon-app/actions/workflows/publish-docker-images.yml/badge.svg)](https://github.com/fboucher/2d6-dungeon-app/actions/workflows/publish-docker-images.yml)  ![Docker Image Version](https://img.shields.io/docker/v/fboucher/2d6-dungeon-app?style=flat&labelColor=brown&color=beige&link=https%3A%2F%2Fhub.docker.com%2Frepository%2Fdocker%2Ffboucher%2F2d6-dungeon-app%2F)

![2d6 Dungeon App](medias/logos/logo-with-name.png)

[2D6 Dungeon](https://drgames.co.uk/2d6-dungeon-a-classic-dungeon-crawler-solo-player-game/) is a classic style dungeon crawler, print and play, roll and write game designed for solo play. You explore randomly generated dungeon rooms, fight monsters and collect treasure as you gain experience and strive to become a legendary adventurer. Every adventure and dungeon is unique. I was created by DR Games and it's a paper and dice game.

This project is a digital version of the game, with creator's approval. It's a web application that allows you to play the game on your computer or mobile device. It's a work in progress. I progress by iteration improuving the code, the struture at each passes.

![Adventure Initialization](medias/2d6_app_game.png)

### 🎲 Try the live demo

A hosted beta of the app is available at **[2d6.c5m-demo.com](https://2d6.c5m-demo.com)**.

> ⚠️ This is a beta: things may break, and saved adventurers and adventures may be reset from time to time.


### Features

- [X] Help with the construction of your adventurer.
- [X] Save and load adventurers & adventures.
- [X] Help with the rules when creating a new room.
- [X] No need of physical dice.
- [X] digital map.
- [X] Help with battle rules  
- [X] Character sheet

📅 Details on the progress of the project can be found on the [project's board](https://github.com/users/FBoucher/projects/13).


### Related Content

While I prototype functionalities, and make progress I create content (blog post and videos) to document my journey. Here the list of the content:

- 📄 [Database to go! The perfect database for developer](https://www.frankysnotes.com/2023/11/database-to-go-perfect-database-for.html)
- 📺 [The perfect database for developers](https://www.youtube.com/watch?v=Y114CBEnPEU)
- 🤳 [Developer Database To Go](https://www.youtube.com/watch?v=1zXFNXxZAZE)
- 📺 [How to Quickly Generate APIs for your Database](https://www.youtube.com/watch?v=-d5PJqEdtyU)
- 📺 [How to Create a DEV Environment with Multiple Dev Containers](https://www.youtube.com/watch?v=sf3Ai4271nA)
 

### Run it Locally

#### For Players (No coding experience needed!)

**Requirements:** [Docker Desktop](https://www.docker.com/products/docker-desktop/) must be installed and running on your computer.

Want to play 2D6 Dungeon? Follow these simple steps:

1. **Create a game folder**
   - Create a new folder on your computer (name it anything you like, e.g., "2d6-game")
   - Open a terminal/command prompt and navigate to that folder

2. **Download the configuration files**
   - Run these commands to download the game configuration:
     ```
     curl -o docker-compose.yml https://raw.githubusercontent.com/FBoucher/2d6-dungeon-app/main/docker-compose.yml
     curl -o .env https://raw.githubusercontent.com/FBoucher/2d6-dungeon-app/main/.env.example
     ```

3. **Customize the settings**
   - Open the `.env` file with a text editor
   - Change `MYSQL_ROOT_PASSWORD=changeme` to a password you choose (something simple is fine)
   - You can leave the other settings as they are

4. **Start the game**
   - Run this command:
     ```bash
     docker compose up -d
     ```
   - Wait a minute for everything to download and start

5. **Play!**
   - Open your web browser and go to: `http://localhost:8080`
   - Start your adventure!

**To stop playing:** Run `docker compose down` in your game folder.

##### Upgrading

When a new version of the app is released, follow these steps in your game folder to update to the latest version:

1. **Stop the running containers:**
   ```bash
   docker compose down
   ```
2. **Pull the updated Docker images:**
   ```bash
   docker compose pull
   ```
3. **Restart the game:**
   ```bash
   docker compose up -d
   ```

> 💡 **Note:** Your campaign and adventurer data are stored in a Docker volume (`db_data`) and are preserved across upgrades.

> ⚠️ **Game content does not update by itself.** If the release notes say that a content refresh is required, follow [Refresh the game content of an existing install](docs/content-refresh.md) instead of the steps above.


#### For Developers

The solution uses .NET Aspire to manage all the services and website.

- You will need [Docker](https://docs.docker.com/desktop/) or [Podman](https://podman.io/), and [.NET 10](https://dotnet.microsoft.com/en-us/download) installed.
- Clone the repository locally.
- Open the solution in VSCode or Visual Studio and press F5. If asked for the starting point of the solution select the orchestrator `AppHost`. Once the solution starts it will:
  - Open the .NET Aspire Dashboard in a web browser.
  - Create a MySQL container, create the database using the SQL script included.
  - Create a data API, in a second container.
  - Start the 2D6 Dungeon webApp.

Once everything is ✅ Running, click on the Endpoint of the webApp

![dotnet Aspire Dashboard showing all the 2D6 components](medias/all-running.png)

The database is created only once. After the game content changes, [refresh the content](docs/content-refresh.md) of an existing install.


### Contributing

**2d6-dungeon-app** is built for the community, by the community - and maintained by Frank Boucher. Your contributions are welcome! There a [diagram](medias/2d6-Dungeon-app_v0-1.png) of the classes services and database tables to help visualizing the structure. Note that it's always evolving.

Take a look at [CONTRIBUTING](/CONTRIBUTING.md) for details.

Join the [Discord](https://discord.gg/6zA3jKw) community to discuss the project, ask questions, and share your ideas.

## Contributors ✨

Thanks goes to these wonderful people ([emoji key](https://allcontributors.org/docs/en/emoji-key)):

<!-- ALL-CONTRIBUTORS-LIST:START - Do not remove or modify this section -->
<!-- prettier-ignore-start -->
<!-- markdownlint-disable -->
<table>
  <tbody>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Gwydione"><img src="https://avatars.githubusercontent.com/u/33662754?v=4?s=100" width="100px;" alt="Gwydione"/><br /><sub><b>Gwydione</b></sub></a><br /><a href="https://github.com/fboucher/2d6-dungeon-app/issues?q=author%3AGwydione" title="Bug reports">🐛</a></td>
    </tr>
  </tbody>
</table>

<!-- markdownlint-restore -->
<!-- prettier-ignore-end -->

<!-- ALL-CONTRIBUTORS-LIST:END -->

This project follows the [all-contributors](https://github.com/all-contributors/all-contributors) specification. Contributions of any kind welcome!