# Runtime descartável

Esta raiz usa uma única chave de state e instancia exclusivamente `backend-ecs` ou `backend-lambda`, conforme `runtime_kind`. O runtime ativo desde 24/07/2026 é `lambda`.

Os arquivos `backend.hcl` e `*.tfvars` operacionais são locais e ignorados pelo Git. Os exemplos versionados contêm a configuração não secreta de produção registrada em 24/07/2026 e devem ser copiados antes do uso.

Trocar `runtime_kind` com o state ocupado não é um fluxo válido. Há duas guardas:

- uma precondition Terraform lê o output do state remoto atual e rejeita um plano com outra arquitetura;
- `Invoke-RuntimeTerraform.ps1` exige a foundation em maintenance, backend/workspace exatos, compara arquitetura e endereços, rejeita create+destroy no mesmo plano e só aceita criação com state vazio;
- cada `plan-*` gera um manifesto com SHA-256; `apply-*` rejeita plano externo, parcial ou alterado e também bloqueia argumentos implícitos via `TF_CLI_ARGS`.

A sequência operacional é:

1. colocar a foundation em `api_mode = "maintenance"`;
2. gerar, revisar e aplicar um plano `-destroy` com o var-file da arquitetura atual;
3. confirmar `terraform state list` sem recursos;
4. executar `terraform init` novamente como checkpoint;
5. gerar, revisar e aplicar o plano com o var-file da arquitetura nova;
6. copiar o output `api_origin` para a foundation e ativá-la após a validação.

Os buckets desta raiz usam destruição de objetos por padrão porque pertencem ao ciclo de vida descartável. Essa configuração nunca deve ser copiada para o frontend ou para o bucket de state.

O backend continua usando a chave histórica `us-runtime` durante a primeira refatoração. Uma eventual mudança para `runtime/terraform.tfstate` deve ocorrer em etapa separada.

## Comandos do runtime ativo

Para consultar ou atualizar a Lambda sem trocar a arquitetura:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\Invoke-RuntimeTerraform.ps1 -Action show-state
terraform validate
terraform plan -var-file=lambda.tfvars -out=runtime.tfplan
terraform show runtime.tfplan
terraform apply runtime.tfplan
```

Um plano estável do runtime Lambda deve terminar em `No changes`.

## Retorno de Lambda para ECS

1. Altere a foundation para `api_mode = "maintenance"` e `api_origin = null`; revise e aplique o plano.
2. Crie `ecs.tfvars` a partir do exemplo. Ele registra por digest a última imagem funcional do ECS; substitua-a somente por outra tag ou digest imutável já publicada.
3. Nesta raiz, gere e revise o plano de destruição:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass `
     -File .\Invoke-RuntimeTerraform.ps1 `
     -Action plan-destroy `
     -RuntimeKind lambda `
     -VarFile lambda.tfvars `
     -PlanFile destroy-lambda.tfplan
   ```

4. Aplique exatamente o plano revisado. O comando confirma o state vazio e executa o novo `terraform init`:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass `
     -File .\Invoke-RuntimeTerraform.ps1 `
     -Action apply-destroy `
     -RuntimeKind lambda `
     -VarFile lambda.tfvars `
     -PlanFile destroy-lambda.tfplan
   ```

   Preserve também o arquivo `destroy-lambda.tfplan.guard.json` criado pelo passo anterior; ele vincula o apply ao plano revisado.

5. Gere, revise e aplique o plano de criação:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass `
     -File .\Invoke-RuntimeTerraform.ps1 `
     -Action plan-create `
     -RuntimeKind ecs `
     -VarFile ecs.tfvars `
     -PlanFile create-ecs.tfplan

   powershell.exe -NoProfile -ExecutionPolicy Bypass `
     -File .\Invoke-RuntimeTerraform.ps1 `
     -Action apply-create `
     -RuntimeKind ecs `
     -VarFile ecs.tfvars `
     -PlanFile create-ecs.tfplan
   ```

   O manifesto `create-ecs.tfplan.guard.json` também precisa acompanhar o plano até o apply.

6. Valide o ALB. Por padrão, sua security group aceita apenas o prefix list origin-facing do CloudFront. Para uma validação direta anterior à ativação, adicione temporariamente o IP do operador como `/32` em `alb_ingress_cidrs`, aplique, teste e remova.
7. Copie o output `api_origin` para a foundation, mantenha `api_origin_id = "api-runtime"` e volte `api_mode` para `active`.

O caminho ECS → Lambda é simétrico: maintenance, `destroy` com `ecs.tfvars`, state vazio, novo `init`, criação com `lambda.tfvars` e ativação da origem na foundation.

## Artefato Lambda

O pacote é recriável a partir do código versionado. Na raiz de runtime, use uma versão nova e imutável:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\Build-LambdaPackage.ps1 -Version 20260725-v3
```

O script publica o projeto, cria um ZIP que contém o conteúdo publicado e imprime `lambda_package_path` e `lambda_source_code_hash` para o var-file. Não sobrescreva uma versão existente. O condicional do módulo evita ler o ZIP durante o destroy quando um hash explícito estiver registrado, mas o artefato ou o código-fonte correspondente deve continuar recuperável para uma recriação.

## Permissões e alertas

A identidade que executa Terraform precisa administrar o runtime. As policies abaixo complementam as permissões existentes do usuário de implantação:

```powershell
aws iam put-user-policy `
  --user-name foton `
  --policy-name FotonLambdaDeployment `
  --policy-document file://lambda-deployment-supplemental-policy.json

aws iam put-user-policy `
  --user-name foton `
  --policy-name FotonEcsDeployment `
  --policy-document file://ecs-deployment-supplemental-policy.json
```

O módulo Lambda cria alarmes para erro de invocação, HTTP 5xx da Function URL, throttling e duração. `alarm_actions = []` mantém os alarmes sem notificação; configure ARNs de SNS no var-file quando houver um canal operacional definido.

## Credencial SMTP do Gmail

O var-file Lambda referencia o segredo existente `higgs-ev/prod/gmail-smtp` pelo nome. O Terraform concede à role da função somente `secretsmanager:GetSecretValue` no padrão de ARN desse nome e publica o nome na variável de ambiente `GMAIL_SMTP_SECRET_ID`. O Terraform não consulta nem lê o segredo, e o valor não é armazenado no state.

O valor do segredo deve ser um JSON com `username` e `appPassword`. `recipient` e `senderName` são opcionais; sem `recipient`, o e-mail é enviado ao próprio `username`.

```json
{
  "username": "conta@gmail.com",
  "appPassword": "senha de app do Google",
  "recipient": "destino@example.com",
  "senderName": "Higgs Energia"
}
```
