pipeline {
    agent any

    options {
        buildDiscarder(logRotator(numToKeepStr: '20'))
        disableConcurrentBuilds()
        skipDefaultCheckout(true)
        timestamps()
    }

    environment {
        DOCKER_IMAGE = 'june4m/learnable'
        DEPLOY_DIR = '/var/jenkins_home/learnable-deploy'
        COMPOSE_PROJECT_NAME = 'learnable'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore, build, and test') {
            steps {
                sh '''
                    set -eu
                    dotnet restore LearnAble.BE.sln
                    dotnet build LearnAble.BE.sln --configuration Release --no-restore
                    dotnet test LearnAble.BE.sln --configuration Release --no-build \
                      --logger "trx;LogFileName=test-results.trx"
                '''
            }
            post {
                always {
                    archiveArtifacts allowEmptyArchive: true,
                        artifacts: '**/TestResults/*.trx',
                        fingerprint: true
                }
            }
        }

        stage('Build and push image') {
            when {
                anyOf {
                    branch 'main'
                    expression { env.GIT_BRANCH == 'origin/main' || env.GIT_BRANCH == 'main' }
                }
            }
            steps {
                script {
                    env.IMAGE_TAG = sh(
                        script: 'git rev-parse --short=12 HEAD',
                        returnStdout: true
                    ).trim()
                }
                withCredentials([usernamePassword(
                    credentialsId: 'dockerhub-credentials',
                    usernameVariable: 'DOCKER_USERNAME',
                    passwordVariable: 'DOCKER_PASSWORD'
                )]) {
                    sh '''
                        set -eu
                        echo "$DOCKER_PASSWORD" | docker login --username "$DOCKER_USERNAME" --password-stdin
                        docker build \
                          --tag "$DOCKER_IMAGE:$IMAGE_TAG" \
                          --tag "$DOCKER_IMAGE:latest" .
                        docker push "$DOCKER_IMAGE:$IMAGE_TAG"
                        docker push "$DOCKER_IMAGE:latest"
                        docker logout
                    '''
                }
            }
        }

        stage('Deploy') {
            when {
                anyOf {
                    branch 'main'
                    expression { env.GIT_BRANCH == 'origin/main' || env.GIT_BRANCH == 'main' }
                }
            }
            steps {
                withCredentials([file(
                    credentialsId: 'learnable-production-env',
                    variable: 'PRODUCTION_ENV_FILE'
                )]) {
                    sh '''
                        set -eu
                        install -d -m 700 "$DEPLOY_DIR"
                        install -m 600 "$PRODUCTION_ENV_FILE" "$DEPLOY_DIR/.env"
                        install -m 600 docker-compose.yml "$DEPLOY_DIR/docker-compose.yml"

                        previous_image="$(docker inspect --format='{{.Config.Image}}' learnable-api 2>/dev/null || true)"

                        cd "$DEPLOY_DIR"
                        docker pull "$DOCKER_IMAGE:$IMAGE_TAG"
                        API_IMAGE="$DOCKER_IMAGE:$IMAGE_TAG" docker compose \
                          --project-name "$COMPOSE_PROJECT_NAME" up -d --remove-orphans api

                        healthy=false
                        for attempt in $(seq 1 18); do
                            status="$(docker inspect --format='{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}' learnable-api 2>/dev/null || true)"
                            if [ "$status" = 'healthy' ]; then
                                healthy=true
                                break
                            fi
                            if [ "$status" = 'unhealthy' ] || [ "$status" = 'exited' ]; then
                                break
                            fi
                            sleep 5
                        done

                        if [ "$healthy" != 'true' ]; then
                            docker logs --tail 100 learnable-api || true
                            if [ -n "$previous_image" ]; then
                                echo "Deployment failed; rolling back to $previous_image"
                                API_IMAGE="$previous_image" docker compose \
                                  --project-name "$COMPOSE_PROJECT_NAME" up -d api
                            fi
                            exit 1
                        fi
                    '''
                }
            }
        }
    }

    post {
        always {
            cleanWs(deleteDirs: true, notFailBuild: true)
        }
    }
}
