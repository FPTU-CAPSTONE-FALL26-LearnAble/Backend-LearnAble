# CD: GitHub Actions → Docker Hub → SSH

Push vào `main` chạy `.github/workflows/cd.yml`: gọi lại workflow CI để build/test
Release, build image, push Docker Hub với tag commit SHA, rồi SSH đến server và
deploy theo digest `repository@sha256:...`. Không deploy PR hoặc nhánh khác.
`workflow_dispatch` cho phép chạy lại trên `main`. Push `main` không chạy CI độc
lập lần thứ hai; PR vào `dev`/`main` và push `dev` vẫn chạy CI như trước.

Mặc định giữ Docker Hub repository `june4m/learnable`, port API `8080`, container
`learnable-api`, Compose project `learnable`, và PostgreSQL bên ngoài. Image build
cho `linux/amd64`; nếu server ARM64, đổi `platforms` trong workflow tương ứng trước
khi chạy. GitHub runner cần truy cập được SSH của server.

## 1. Chuẩn bị Linux server

EC2 được tạo thủ công trên AWS Console. Với Ubuntu 24.04 x86_64, dùng
`SSH_USER=ubuntu`, `SSH_PORT=22` và Elastic IP của máy cho `SSH_HOST`.
Có thể dùng [scripts/bootstrap-ec2.sh](../scripts/bootstrap-ec2.sh) làm User data
khi tạo máy, hoặc chép lên server và chạy `sudo bash bootstrap-ec2.sh`.
Chờ `/opt/learnable/.bootstrap-complete` trước lần deploy đầu tiên.
CD qua SSH cần key pair và inbound TCP 22 từ địa chỉ của runner được phép.

Cài Docker Engine, Compose v2 hỗ trợ `up --wait --wait-timeout`, Bash và `flock`
(gói util-linux). Tạo user deploy, cho phép user chạy Docker và đăng nhập SSH bằng
key riêng. Quyền truy cập Docker tương đương quyền quản trị host.

Ví dụ tạo thư mục (thay `deploy` bằng user SSH thực tế):

```bash
sudo install -d -m 700 -o deploy -g deploy /opt/learnable
```

Lưu production `.env` tại `/opt/learnable/.env`, owner là user deploy, mode `600`.
Không commit hoặc upload file này lên workflow. Các biến bắt buộc giữ như Compose:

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

Nếu Docker Hub repository private, đăng nhập registry **một lần trên server bằng
chính user deploy**, dùng token chỉ có quyền pull:

```bash
docker login --username YOUR_DOCKERHUB_USER
```

Nhập token ở prompt. Token push của Actions và token pull trên server độc lập.
Không cần Git checkout, .NET SDK hoặc Jenkins trên server.

## 2. Cấu hình GitHub

Trong **Settings → Secrets and variables → Actions**, thêm repository secrets:

| Secret | Giá trị |
| --- | --- |
| `DOCKERHUB_USERNAME` | Docker Hub username có quyền push |
| `DOCKERHUB_TOKEN` | Docker Hub access token có quyền push repository |

Repository variable `DOCKER_IMAGE` có thể đổi thành `namespace/repository` khác;
nếu bỏ trống, dùng `june4m/learnable`. Workflow này cấu hình cho Docker Hub.

Tạo GitHub Environment **production**, giới hạn deployment branch là `main`, rồi
thêm environment secrets:

| Secret | Giá trị |
| --- | --- |
| `SSH_HOST` | Public IPv4 hoặc DNS server, không có protocol |
| `SSH_USER` | User deploy trên server |
| `SSH_PORT` | Port SSH, mặc định `22` |
| `SSH_PRIVATE_KEY` | Toàn bộ private key OpenSSH không có passphrase, gồm header/footer |
| `SSH_KNOWN_HOSTS` | Dòng known_hosts của server đã đối chiếu fingerprint qua kênh tin cậy |

Public key tương ứng phải có trong `~/.ssh/authorized_keys` của user deploy.
Lấy host key bằng `ssh-keyscan -p PORT HOST` trên máy quản trị, đối chiếu fingerprint
với server trước khi lưu. Với port khác 22, giữ định dạng `[HOST]:PORT`.
Workflow bật `StrictHostKeyChecking=yes`; không tự tin cậy host key lấy qua mạng
trong mỗi lần deploy. Không dán private key hoặc token vào YAML.

## 3. Chuyển từ Jenkins

1. Disable job Jenkins và webhook GitHub cũ để tránh hai hệ thống cùng deploy.
2. Chép production `.env` từ Jenkins credential hoặc deployment directory hiện tại
   sang `/opt/learnable/.env` một cách bảo mật. Không hiển thị nội dung ra log.
   Đường dẫn pipeline cũ là `/var/jenkins_home/learnable-deploy` bên trong Jenkins.
3. Nếu API đã chạy, chép **Compose file đang dùng của bản hiện tại** vào
   `/opt/learnable/docker-compose.yml`. File này dùng cho rollback lần chuyển đầu.
   Kiểm tra API hiện tại thuộc project `learnable`; nếu khác, cần chuyển ownership
   container trong cửa sổ bảo trì để tránh xung đột tên `learnable-api`.
4. Cấu hình server/GitHub như trên rồi merge lên `main`, hoặc chạy CD bằng
   **Actions → CD - Docker Hub & SSH → Run workflow → main**.
5. Khi deployment mới healthy, dừng Jenkins bằng `docker stop learnable-jenkins`.
   Giữ nguyên container/volume Jenkins để còn bản sao cấu hình; không xóa volume
   hoặc chạy `down -v` trong lúc chuyển đổi. Có thể đóng port Jenkins 8081/50000.

Các file Jenkins trong repo được thay bằng workflow và script mới; refactor này
không tự dừng Jenkins, gửi secrets hay thực hiện deploy thật.

## 4. Health check, rollback và vận hành

Mỗi run upload Compose/script vào `/opt/learnable/releases/<run-id>-<attempt>`.
Script dùng `.env` trên server, kiểm tra Compose không in secrets, pull image trước
khi thay container, rồi chờ health check tối đa 120 giây. GitHub concurrency và
server `flock` ngăn deploy đồng thời. Không hủy run đang deploy giữa chừng.

Nếu startup/health check thất bại, script dùng image ID cũ được giữ bằng local tag
và Compose cũ để rollback, rồi kiểm tra health lần nữa. Workflow vẫn báo failed
khi đã rollback; nếu rollback cũng lỗi, cần can thiệp server. Lần deploy đầu tiên
không có image cũ thì không rollback được. Script không in application logs vì
chúng có thể chứa dữ liệu nhạy cảm; kiểm tra trực tiếp trên server khi cần.

Sau thành công, Compose hiện tại được lưu tại `/opt/learnable/docker-compose.yml`;
image hiện tại (hoặc image rollback) lưu tại `.deployed-image.env`. Khi thao tác
Compose thủ công phải nạp cả hai env file để không quay về tag mặc định `latest`:

```bash
cd /opt/learnable
docker compose -p learnable --env-file .env --env-file .deployed-image.env ps
docker compose -p learnable --env-file .env --env-file .deployed-image.env up -d --wait api
```

Để quay về một digest đã biết, dùng script release đã kiểm tra:

```bash
bash /opt/learnable/releases/RUN-ID-ATTEMPT/deploy.sh 'june4m/learnable@sha256:FULL_DIGEST'
```

Lệnh dùng Compose của release được chọn. Giữ lại release và rollback image cần
thiết; không prune image/cleanup release đang deploy hoặc còn cần rollback.
Không tự động migrate database trong CD. `/health` hiện chỉ xác nhận API phản hồi,
không xác nhận kết nối PostgreSQL. Compose thay container tại chỗ nên có downtime
ngắn; đây không phải triển khai rolling hoặc zero downtime.

Tham khảo: [Docker GitHub Actions](https://docs.docker.com/build/ci/github-actions/)
và [GitHub reusable workflows](https://docs.github.com/en/actions/how-tos/reuse-automations/reuse-workflows).
