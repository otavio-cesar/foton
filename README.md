# Higgs Energia — landing page EV

Landing page e API de orçamento para instalação de carregadores de veículos elétricos.

## Arquitetura atual

Produção usa:

- Angular 20 em bucket S3 privado, entregue pelo CloudFront;
- API .NET 10 em AWS Lambda, exposta por Function URL privada (`AWS_IAM`) e OAC do CloudFront;
- um objeto JSON no S3 por orçamento, com gravação condicional e idempotência;
- Route 53 e certificado ACM para `higgsenergia.com.br`;
- Terraform modularizado com uma foundation persistente e um único runtime descartável.

O runtime ativo está em `us-east-1` com `runtime_kind = "lambda"`. A separação de states permite destruir Lambda e reprovisionar ECS — ou fazer o caminho inverso — sem incluir domínio, CloudFront, frontend ou bucket de state no `destroy`.

Kubernetes, EKS, EC2, RDS e Ansible não fazem parte da arquitetura atual nem do caminho planejado e, por isso, não são mantidos neste repositório.

## Estrutura

```text
apps/web                     frontend Angular
src/Foton.Api                API HTTP .NET 10
src/Foton.Application        casos de uso e contratos
src/Foton.Domain             entidades e regras de domínio
src/Foton.Infrastructure     persistência SQLite usada pelo runtime ECS
src/Foton.Infrastructure.S3  persistência S3 usada pelo runtime Lambda
src/Foton.Lambda             handler AWS Lambda
tests/Foton.Lambda.Tests     testes do handler e da idempotência S3
deploy/docker                imagens da API e do frontend
docker-compose.yml           ambiente local integrado
infra/environments/prod      roots foundation e runtime ativos
infra/modules                módulos edge, static-site, backend-ecs e backend-lambda
infra/aws-static-ecs*        raízes históricas, mantidas como registro da migração
infra/terraform-backend      bootstrap do state remoto
docs/ambiente-local.md       execução e validação local
docs/plano-migracao-lambda.md decisão e runbook de alternância
```

As raízes históricas não devem mais receber `plan` ou `apply`. Toda operação de produção parte de `infra/environments/prod/foundation` ou `infra/environments/prod/runtime`.

## Execução local

O caminho mais próximo do ambiente publicado usa Docker Compose:

```powershell
docker compose up --build
```

- site: `http://localhost:4200`
- API: `http://localhost:8080`
- health check: `http://localhost:8080/health`

O volume `foton_sqlite_data` preserva o banco entre reinicializações. Veja também [Ambiente local](docs/ambiente-local.md) para executar frontend e backend sem containers.

## Validação

```powershell
dotnet test tests/Foton.Lambda.Tests/Foton.Lambda.Tests.csproj -c Release
npm ci --prefix apps/web
npm run build --prefix apps/web
docker compose config
```

## Infraestrutura de produção

O inventário das stacks e seus limites de responsabilidade está em [infra/README.md](infra/README.md). Antes de qualquer alteração:

1. inicialize a pasta com o `backend.hcl` correto;
2. use sempre o arquivo de variáveis explícito do ambiente;
3. salve o plano e revise todos os `create`, `update` e `destroy`;
4. aplique exatamente o plano revisado;
5. rejeite qualquer substituição inesperada de CloudFront, Route 53, ACM, buckets ou runtime.

Nunca execute `terraform destroy` na foundation. A troca de arquitetura exige maintenance, `destroy` completo do runtime, confirmação de state vazio, novo `terraform init` e só então o `apply` da arquitetura de destino. A precondition Terraform e o wrapper versionado em `environments/prod/runtime` bloqueiam um plano direto de Lambda para ECS ou vice-versa.

## Alternância do runtime

Lambda está ativa. O módulo ECS permanece disponível para retorno controlado, mas as duas arquiteturas nunca devem coexistir no state ou ser trocadas em um único `apply`.

Sequência operacional e critérios de aceite: [Plano de alternância entre ECS e Lambda e modularização do Terraform](docs/plano-migracao-lambda.md).
