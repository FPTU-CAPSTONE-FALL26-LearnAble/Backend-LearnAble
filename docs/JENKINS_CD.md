# Jenkins CD setup

This setup runs Jenkins in Docker on the same Linux host that runs the LearnAble
API. A push to `main` tests the solution, publishes an immutable Docker image,
updates the API container, checks `/health`, and rolls back if the new container
does not become healthy.

## 1. Start Jenkins on the deployment host

Docker Engine and Docker Compose v2 must already be installed.

```bash
cp .env.jenkins.example .env.jenkins
stat -c '%g' /var/run/docker.sock
```

Put the group ID printed by `stat` in `DOCKER_GID` inside `.env.jenkins`, then run:

```bash
docker compose --env-file .env.jenkins -f docker-compose.jenkins.yml up -d --build
docker exec learnable-jenkins cat /var/jenkins_home/secrets/initialAdminPassword
```

Open `http://<server-ip>:8081`, enter the initial password, and create the admin
account. The required plugins are already installed in the custom image.

Keep Jenkins behind HTTPS and authentication if it is internet-accessible. Port
`50000` is only needed for inbound Jenkins agents; do not expose it in the cloud
firewall when no inbound agents are used. Mounting the Docker socket gives the
Jenkins container administrator-level control of the Docker host, so restrict
Jenkins administrator access accordingly.

## 2. Add Jenkins credentials

In **Manage Jenkins > Credentials > System > Global credentials**, add:

1. **Username with password**, ID `dockerhub-credentials`: Docker Hub username and
   an access token with permission to push `june4m/learnable`.
2. **Secret file**, ID `learnable-production-env`: a production `.env` containing:

```dotenv
DB_HOST=your-postgres-host
DB_PORT=5432
DB_NAME=your-database
DB_USER=your-database-user
DB_PASSWORD=replace-me
JWT_SECRET=replace-with-a-long-random-secret
JWT_ISSUER=LearnAble
JWT_AUDIENCE=LearnAble
JWT_ACCESS_TOKEN_EXPIRY_MINUTES=15
JWT_REFRESH_TOKEN_EXPIRY_DAYS=7
SWAGGER_ENABLED=false
```

If the GitHub repository is private, also add a GitHub personal access token as a
Jenkins username/password credential. Do not put either secret in this repository.

## 3. Create the pipeline

1. Select **New Item**, enter `LearnAble-CD`, choose **Pipeline**, and select OK.
2. Under **Build Triggers**, enable **GitHub hook trigger for GITScm polling**.
3. Under **Pipeline**, select **Pipeline script from SCM** and **Git**.
4. Enter the repository HTTPS URL and select the GitHub credential if it is private.
5. Set **Branch Specifier** to `*/main` and **Script Path** to `Jenkinsfile`.
6. Save and choose **Build Now** once. Confirm the test, image push, deployment,
   and health-check stages all pass.

The first successful deployment stores the deployment Compose file and production
environment in a private Docker volume. Jenkins replaces these on every deployment.

## 4. Add the GitHub webhook

After the pipeline succeeds manually, add this webhook in the GitHub repository:

```text
Payload URL:  https://<your-jenkins-domain>/github-webhook/
Content type: application/json
Events:       Just the push event
Active:       enabled
```

For a temporary direct-port setup, the payload URL can be
`http://<server-ip>:8081/github-webhook/`. Allow GitHub to reach that endpoint in
the server firewall/security group. A reverse proxy with a valid HTTPS certificate
is recommended.

## Operations

```bash
# Jenkins status and logs
docker compose --env-file .env.jenkins -f docker-compose.jenkins.yml ps
docker compose --env-file .env.jenkins -f docker-compose.jenkins.yml logs -f jenkins

# Restart Jenkins without losing its configuration
docker compose --env-file .env.jenkins -f docker-compose.jenkins.yml restart jenkins
```

Jenkins configuration lives in the `jenkins_home` volume. Do not run `docker
compose down -v` unless intentionally deleting Jenkins configuration and the saved
deployment environment.
