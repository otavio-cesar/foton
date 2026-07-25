# Infraestrutura

O Terraform de produção está modularizado em uma fundação persistente e um runtime descartável. Há uma única arquitetura de runtime ativa; em 24/07/2026 ela é Lambda em `us-east-1`.

## Inventário ativo

| Diretório | Responsabilidade | State |
| --- | --- | --- |
| `environments/prod/foundation` | frontend S3, CloudFront, OACs, maintenance, Route 53 e ACM | `foton-ev/prod/global-edge/terraform.tfstate` |
| `environments/prod/runtime` | exatamente um de `backend-lambda` ou `backend-ecs` | `foton-ev/prod/us-runtime/terraform.tfstate` |
| `modules` | módulos `static-site`, `edge`, `backend-lambda` e `backend-ecs` | não possui state |
| `terraform-backend` | bucket versionado que armazena os states remotos | state local do bootstrap |

`aws-static-ecs` e `aws-static-ecs-us` são raízes históricas. Os recursos persistentes foram movidos/importados para a foundation e o state do runtime histórico foi esvaziado antes da criação da Lambda. Não execute novos `plan`, `apply` ou `destroy` nessas pastas.

## O que não faz parte da arquitetura

Não há trilha mantida para:

- Kubernetes ou EKS;
- EC2 administrada diretamente;
- RDS PostgreSQL;
- Ansible;
- runtime paralelo em `sa-east-1`.

O ambiente local é atendido por `docker-compose.yml` e pelos Dockerfiles em `deploy/docker`.

## Regra de segurança

Cada root ativa é uma unidade de operação independente. Sempre confirme o backend e o state antes de gerar um plano:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform state list
terraform validate
terraform plan -var-file=lambda.tfvars -out=review.tfplan
terraform show review.tfplan
terraform apply review.tfplan
```

Na foundation, o var-file ativo é `prod.tfvars`; no runtime Lambda, `lambda.tfvars`. Nunca execute `destroy` na foundation ou no bootstrap. Um `destroy` operacional deve ser planejado somente em `environments/prod/runtime`, depois de ativar maintenance na foundation.

## Alternância ECS/Lambda

Não altere `runtime_kind` com o state ocupado. A precondition que lê o state remoto rejeita essa troca, e `environments/prod/runtime/Invoke-RuntimeTerraform.ps1` controla os planos de destruição e criação. Destrua o runtime atual, confirme `terraform state list` vazio, execute `terraform init` novamente e então aplique o var-file de destino. O procedimento completo e a evidência da primeira execução estão no [plano de alternância](../docs/plano-migracao-lambda.md).
