# Foundation persistente

Esta raiz administra apenas recursos que sobrevivem à troca de runtime:

- S3 privado do frontend;
- CloudFront, OACs e modo de manutenção;
- Route 53 e ACM;
- policy que autoriza a distribuição a ler o frontend.

Use sempre a chave de state `global-edge`. Em 24/07/2026, o frontend foi removido do state histórico `us-runtime` com `destroy = false` e importado nesta raiz; CloudFront, Route 53 e ACM foram adotados pelos módulos com `moved` blocks, sem recriação.

`api_mode = "maintenance"` associa uma CloudFront Function aos comportamentos `/api/*` e `/health`. Ela devolve `503` sem acessar uma origem, portanto `api_origin` pode ser `null` enquanto o runtime não existe.

`terraform.tfvars.example` registra a origem ativa atual. `maintenance.tfvars.example` contém a configuração segura usada durante uma alternância; copie cada exemplo para um arquivo local sem o sufixo `.example` antes de planejar.

Não execute `terraform destroy` nesta raiz. Os recursos centrais persistentes têm `prevent_destroy`, e os providers aceitam somente a conta de produção `045444243386`.

## Operação

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform state list
terraform validate
terraform plan -var-file=prod.tfvars -out=foundation.tfplan
terraform show foundation.tfplan
terraform apply foundation.tfplan
```

Em modo ativo, copie literalmente o output `api_origin` do runtime e use o ID estável `api-runtime`. Em modo de manutenção, use `api_origin = null`. A distribuição, o bucket do frontend, o domínio, o certificado e o bucket de state nunca entram no `destroy` do runtime.

Os blocos em `state-migration.tf` registram a adoção inicial e permanecem como histórico declarativo; após a importação eles são no-op.
