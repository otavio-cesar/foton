# Plano de alternância entre ECS e Lambda e modularização do Terraform

Data de referência: 24/07/2026.

Este documento substitui a estratégia de coexistência definida em 16/07/2026.

## Status da primeira execução — concluída em 24/07/2026

A primeira alternância ECS → Lambda foi executada em produção:

- a foundation persistente foi adotada pela nova raiz sem recriar o bucket do frontend, o CloudFront, o certificado ACM ou os registros Route 53;
- a API foi colocada em manutenção durante a troca;
- o ECS, o ALB, a VPC, as sub-redes, os security groups, os agendamentos e o bucket descartável do SQLite foram destruídos;
- o state histórico `foton-ev/prod/us-runtime/terraform.tfstate` foi confirmado vazio e reinicializado antes da criação do novo runtime;
- o runtime `lambda` foi provisionado em `us-east-1`, com Function URL privada por `AWS_IAM`, bucket S3 próprio, logs e alarmes;
- o CloudFront foi apontado para a Function URL usando OAC e voltou para `api_mode = "active"`;
- o frontend foi recompilado e publicado com idempotência e assinatura de payload compatíveis com a origem Lambda;
- `GET /health`, CORS, criação `201`, repetição idempotente, conflito `409`, bloqueio sem hash e bloqueio do acesso direto não assinado foram validados;
- os planos finais da foundation e do runtime retornaram `No changes`.
- uma precondition que lê o próprio state remoto e um wrapper operacional passaram a bloquear a troca direta de `runtime_kind`;
- planos criados pelo wrapper passaram a usar manifesto SHA-256, impedindo apply de plano parcial, externo ou alterado;
- as raízes históricas foram colocadas em quarentena por validação de variável.
- a persistência foi endurecida para reservar `Received` antes do notifier; 11 testes, incluindo concorrência controlada, passaram;
- a Lambda foi atualizada com o pacote `20260724-v2` e ganhou alarme específico para HTTP 5xx.

O runtime ativo é `runtime_kind = "lambda"`. Não há cluster ECS, ALB, VPC ou agendamento legado ativo. A chave histórica do state foi mantida deliberadamente nesta primeira refatoração:

```text
foundation: foton-ev/prod/global-edge/terraform.tfstate
runtime:    foton-ev/prod/us-runtime/terraform.tfstate
```

Os states anteriores à troca foram copiados para:

```text
foton-ev/prod/backups/2026-07-24-pre-lambda/global-edge.tfstate
foton-ev/prod/backups/2026-07-24-pre-lambda/us-runtime.tfstate
```

O retorno Lambda → ECS permanece suportado pelo mesmo processo destrutivo e controlado: manutenção, plano `-destroy` do Lambda, state vazio, novo `terraform init`, criação do ECS e reativação da nova origem na foundation. O módulo e o plano de criação ECS foram validados estaticamente, mas esse caminho inverso ainda não foi executado ao vivo; seu ensaio e a medição do RTO reverso continuam pendentes.

## Resumo da decisão

A infraestrutura terá uma única arquitetura de runtime ativa por vez:

```hcl
runtime_kind = "ecs"
```

ou:

```hcl
runtime_kind = "lambda"
```

Os dois módulos existirão no código, mas nunca ficarão provisionados simultaneamente. A troca será destrutiva e terá indisponibilidade planejada da API:

1. colocar a API em modo de manutenção na camada persistente;
2. destruir completamente o runtime atual;
3. confirmar que o state de runtime ficou vazio;
4. selecionar a arquitetura de destino;
5. inicializar, planejar e provisionar o novo runtime;
6. atualizar o CloudFront para a nova origem;
7. validar a API e encerrar a manutenção.

O caminho inverso deve usar exatamente o mesmo procedimento. Portanto, “reversível” significa destruir o runtime atual e reprovisionar o anterior, e não realizar um rollback instantâneo.

`terraform init` apenas inicializa o diretório, o backend, os providers e os módulos. O provisionamento exige `terraform plan` e `terraform apply`.

## Linha de base registrada

Em 16/07/2026:

- o domínio e o frontend respondiam com HTTP 200 pelo CloudFront;
- `GET /health` respondia HTTP 200;
- o state `global-edge` continha CloudFront, OAC, Route 53 e ACM;
- o state `us-runtime` continha S3 do frontend, S3 do SQLite, VPC, ALB, ECS, IAM e logs;
- o serviço ECS em `us-east-1` estava ativo com uma task;
- o cluster e o serviço antigos de `sa-east-1` estavam `INACTIVE`, sem tasks;
- não havia instâncias EC2 do projeto em `sa-east-1` ou `us-east-1`.

As raízes históricas são:

```text
infra/aws-static-ecs       camada global
infra/aws-static-ecs-us    runtime de produção em us-east-1
infra/terraform-backend    bucket dos states
```

Os nomes históricos podem permanecer durante a primeira refatoração. Renomear diretórios, alterar endereços de recursos e trocar chaves de backend no mesmo passo aumenta desnecessariamente o risco.

## Escopo

Este plano inclui:

- modularizar o Terraform sem recriar a infraestrutura antes da troca;
- separar a fundação persistente do runtime descartável;
- preservar o frontend, o domínio, o certificado e o bucket de state;
- permitir alternância destrutiva entre ECS e Lambda;
- manter a mesma interface HTTP pública;
- tornar a configuração regional reutilizável;
- produzir artefatos imutáveis e reproduzíveis para os dois runtimes;
- ensaiar os fluxos ECS → Lambda e Lambda → ECS.

Estão fora do escopo:

- coexistência ou tráfego simultâneo entre ECS e Lambda;
- migração, reconciliação ou preservação dos dados atuais do SQLite/S3;
- EKS, Kubernetes, EC2 administrada diretamente, RDS e Ansible;
- troca automática de runtime sem revisão humana;
- atualização do runtime por simples mudança de `runtime_kind` em um state ainda ocupado.

## Invariantes

A evolução deve preservar:

- `https://higgsenergia.com.br` e `https://www.higgsenergia.com.br`;
- o frontend privado atrás do CloudFront;
- o contrato público `POST /api/quotes`;
- resposta `201 Created` para um orçamento criado;
- `GET /health`;
- CORS para os dois domínios públicos;
- um único runtime capaz de receber gravações;
- dados e buckets privados e criptografados;
- um único bucket remoto de state, fora das stacks operacionais;
- states separados por ciclo de vida;
- planos salvos, revisados e aplicados sem regeneração.

Nenhuma fase pode:

- executar `terraform destroy` na fundação;
- destruir CloudFront, Route 53, ACM, o frontend ou o bucket de state durante a troca de runtime;
- criar Lambda enquanto recursos do ECS ainda estiverem no state de runtime;
- criar ECS enquanto recursos da Lambda ainda estiverem no state de runtime;
- trocar `runtime_kind` e aplicar um plano que destrua uma arquitetura e crie a outra simultaneamente;
- manter o mesmo recurso sob propriedade de dois states;
- usar `prevent_destroy` como substituto para a separação correta dos states;
- usar `-target` no fluxo operacional normal;
- aplicar um plano em conta, região, backend ou chave de state inesperados.

## Arquitetura-alvo

```text
Bucket S3 do Terraform state
   |
   |-- foundation state
   |     |
   |     +-- Route 53
   |     +-- ACM
   |     +-- CloudFront e OACs
   |     +-- S3 privado do frontend
   |     +-- policies e bindings da camada de borda
   |
   +-- runtime state
         |
         +-- runtime_kind=ecs
         |     |
         |     +-- VPC e rede
         |     +-- ALB
         |     +-- ECS
         |     +-- IAM e logs
         |     +-- SQLite/S3 descartável
         |
         ou
         |
         +-- runtime_kind=lambda
               |
               +-- Lambda
               +-- Function URL privada, ou API Gateway
               +-- IAM, logs e alarmes
               +-- S3 de orçamentos descartável
```

Em operação normal:

```text
Route 53
   |
CloudFront
   |------------------------> S3 privado do frontend
   |
   +-- /api/* e /health ----> única origem ativa
```

Durante a troca:

```text
CloudFront
   |------------------------> frontend continua disponível
   |
   +-- /api/* e /health ----> resposta de manutenção
```

A camada de borda deve suportar um modo explícito de manutenção para que a distribuição permaneça válida enquanto o state de runtime estiver vazio.

## Organização dos backends e states

“Backend da aplicação” e “backend do Terraform” são conceitos diferentes:

- ECS e Lambda são alternativas de backend da aplicação;
- o backend do Terraform é o local onde o state é armazenado.

Será usado um único bucket S3 de state, já criado pelo bootstrap, com chaves independentes:

```text
foton-ev/prod/global-edge/terraform.tfstate
foton-ev/prod/runtime/terraform.tfstate
```

Na primeira refatoração:

- a chave `global-edge` pode ser mantida e passar a representar a fundação completa;
- a chave atual `us-runtime` pode ser mantida temporariamente para o runtime;
- a mudança de `us-runtime` para `runtime` deve ocorrer, se desejada, em uma etapa posterior e exclusiva.

Não serão usados:

- dois buckets de state;
- workspaces para representar ECS e Lambda;
- arquivos de backend diferentes como seletor de arquitetura;
- dois states independentes, um para ECS e outro para Lambda.

Há um único state de runtime. Ele contém ECS ou Lambda, é esvaziado pelo destroy e depois reutilizado para a arquitetura de destino.

O bootstrap do bucket de state permanece fora de qualquer `destroy` operacional.

## Proposta de módulos e raízes

```text
infra/
  modules/
    edge/
    static-site/
    backend-ecs/
    backend-lambda/
  environments/
    prod/
      foundation/
      runtime/
  terraform-backend/
```

Responsabilidades:

| Módulo | Recursos |
| --- | --- |
| `edge` | CloudFront, OACs, comportamentos, modo de manutenção e configuração da origem ativa |
| `static-site` | bucket do frontend, bloqueio público, criptografia e versionamento |
| `backend-ecs` | VPC, sub-redes, rotas, security groups, ALB, ECS, IAM, logs, agenda e SQLite/S3 |
| `backend-lambda` | Lambda, Function URL, IAM, logs, alarmes e S3 de orçamentos |

A rede permanece dentro de `backend-ecs`, pois existe exclusivamente para esse runtime e deve ser destruída com ele. Ela só deve virar um módulo separado caso apareça outro consumidor real.

Policies que conectam dois módulos, como CloudFront → S3 do frontend, devem ficar na raiz `foundation`, por exemplo em `bindings.tf`. Assim:

1. `static-site` cria o bucket e expõe ARN e domínio;
2. `edge` recebe o domínio e cria a distribuição;
3. `bindings.tf` recebe outputs dos dois módulos e cria a policy;
4. não existe dependência circular entre módulos.

IAM, logs e alarmes específicos permanecem dentro do módulo de seu runtime. Não devem existir wrappers para recursos isolados sem benefício de reutilização ou ciclo de vida.

## Seleção exclusiva do runtime

A raiz `environments/prod/runtime` aceita somente:

```hcl
variable "runtime_kind" {
  type = string

  validation {
    condition     = contains(["ecs", "lambda"], var.runtime_kind)
    error_message = "runtime_kind deve ser ecs ou lambda."
  }
}
```

Instanciação exclusiva:

```hcl
module "ecs" {
  for_each = var.runtime_kind == "ecs" ? { active = true } : {}
  source   = "../../../modules/backend-ecs"
}

module "lambda" {
  for_each = var.runtime_kind == "lambda" ? { active = true } : {}
  source   = "../../../modules/backend-lambda"
}
```

A raiz deve salvar no state:

```hcl
output "runtime_kind" {
  value = var.runtime_kind

  precondition {
    condition = (
      local.state_runtime_kind == null ||
      local.state_runtime_kind == var.runtime_kind
    )
    error_message = "Direct runtime replacement is blocked."
  }
}
```

A precondition lê o output `runtime_kind` do próprio state remoto antes de aceitar o plano. O wrapper `Invoke-RuntimeTerraform.ps1` também compara o valor solicitado com `terraform output -raw runtime_kind`, exige maintenance e valida as ações do plano. Se as arquiteturas forem diferentes e o state não estiver vazio, a operação falha e exige o destroy separado.

Os módulos expõem o mesmo contrato de origem:

```hcl
api_origin = {
  kind        = "alb" # ou "lambda"
  domain_name = "..."
}
```

A raiz `foundation` recebe esse contrato somente depois de o novo runtime existir e estar saudável. Durante o intervalo, usa o modo de manutenção e não depende de um output presente no state de runtime.

## Dependências entre foundation e runtime

As dependências serão resolvidas em aplicações sequenciais:

1. a fundação já existe e expõe o ARN/ID da distribuição;
2. o runtime Lambda pode receber esse ARN como variável para restringir a invocação;
3. o runtime é criado e expõe `api_origin`;
4. a fundação é aplicada novamente com a nova origem;
5. o modo de manutenção é removido.

O ARN da distribuição pode ser fornecido por variável explícita ou output remoto. A origem da API deve ser transferida de forma explícita pelo procedimento de implantação. Nenhum state pode administrar recursos pertencentes ao outro.

## Independência de região

Os módulos não devem conter `us`, `sa`, `us-east-1` ou `sa-east-1` em seus nomes lógicos. A região entra pelo provider da raiz:

```hcl
variable "runtime_region" {
  type = string
}

provider "aws" {
  region = var.runtime_region
}
```

Exceção: o certificado usado pelo CloudFront permanece em `us-east-1`, conforme exigência do serviço, por meio de provider com alias na raiz `foundation`.

O prefixo físico deve ser independente da região:

```hcl
resource_name_prefix = "foton-ev-prod-us"
```

Durante a modularização, os nomes físicos atuais devem ser preservados. Depois que uma arquitetura for destruída, sua recriação pode reutilizar os mesmos nomes desde que não haja recursos órfãos.

## Modularização sem recriar a produção

### Etapa 1 — inventário, backup e congelamento

1. Fazer backup dos states `global-edge` e `us-runtime`.
2. Salvar `terraform state list` das duas raízes.
3. Registrar outputs, IDs, nomes físicos, providers e chave de cada backend.
4. Confirmar health check e criação de orçamento.
5. Identificar recursos existentes fora do state.
6. Congelar alterações paralelas na infraestrutura.

Os agendamentos ECS atualmente criados parcialmente fora do Terraform devem ser importados ou removidos explicitamente antes do destroy. Eles não podem sobreviver como recursos órfãos.

### Etapa 2 — extrair módulos dentro dos states atuais

1. Criar `edge`, `static-site` e `backend-ecs`.
2. Manter temporariamente as raízes históricas.
3. Adicionar um `moved` block para cada endereço alterado dentro do mesmo state.
4. Executar `terraform plan` contra os states reais.
5. Aceitar apenas movimentos de endereço.
6. Não aceitar `add`, `change`, `replace` ou `destroy` inesperado.
7. Aplicar os planos salvos e manter os `moved` blocks versionados.

Exemplo:

```hcl
moved {
  from = aws_ecs_cluster.main
  to   = module.ecs.aws_ecs_cluster.main
}
```

### Etapa 3 — mover o frontend para a fundação

O state `us-runtime` atual também contém o S3 do frontend. Ele deve sair desse state antes do primeiro destroy.

Recursos a transferir:

- bucket do frontend;
- bloqueio de acesso público;
- criptografia;
- versionamento;
- policy de acesso pelo CloudFront.

`moved` blocks não transferem recursos entre states. A migração deve usar:

- `removed` blocks com `destroy = false` no state de origem;
- `import` blocks no state de destino;
- backups e planos salvos nas duas raízes.

Se for adotada a migração declarativa com `removed` e `import`, a versão mínima do Terraform deve ser elevada para `>= 1.7.0`.

Critério de aceite:

- o state da fundação passa a administrar o frontend;
- o state de runtime deixa de listar qualquer recurso persistente;
- as duas raízes produzem planos vazios;
- o frontend continua respondendo pelo domínio.

`prevent_destroy` não resolve essa separação: ele apenas faria o destroy do runtime falhar.

### Etapa 4 — criar as raízes neutras

Depois de pelo menos uma aplicação estável dos módulos:

1. criar `environments/prod/foundation`;
2. criar `environments/prod/runtime`;
3. manter inicialmente os backends e chaves atuais;
4. fornecer `runtime_region = "us-east-1"`;
5. fornecer `runtime_kind = "ecs"`;
6. confirmar planos vazios;
7. atualizar os procedimentos operacionais;
8. somente então descontinuar as raízes históricas.

Mover arquivos de diretório não altera recursos. Trocar endereços do state ou chaves do backend altera a unidade de gerenciamento e deve ser tratado separadamente.

### Etapa 5 — tornar o runtime integralmente descartável

O state de runtime deve conter apenas recursos que podem ser destruídos:

- compute;
- rede exclusiva;
- balanceador ou endpoint;
- IAM específico;
- logs e alarmes específicos;
- buckets de persistência do runtime.

Os dados atuais do SQLite/S3 não precisam ser migrados, reconciliados ou preservados. Os buckets de persistência de ECS e Lambda são descartáveis nesta fase.

Como buckets versionados podem impedir a destruição enquanto contiverem objetos ou versões, o plano deve:

- habilitar destruição explícita dos objetos, quando apropriado; ou
- executar uma limpeza prévia documentada;
- nunca aplicar essa regra ao S3 do frontend ou ao bucket de state.

Mesmo descartáveis, os buckets de runtime continuam privados, criptografados e protegidos por IAM mínimo.

## Infraestrutura Lambda

Com `runtime_kind = "lambda"`, o módulo cria:

- bucket S3 privado para um JSON por orçamento;
- bloqueio de acesso público;
- criptografia em repouso;
- versionamento, se mantido, compatível com o destroy planejado;
- role de execução da Lambda;
- policy mínima para gravar, ler e listar apenas o prefixo necessário;
- Lambda .NET publicada como ZIP imutável e fora de VPC;
- Function URL com autenticação `AWS_IAM`;
- permissões de invocação limitadas à distribuição CloudFront;
- log group com retenção definida;
- alarmes de erro de invocação, HTTP 5xx da Function URL, throttling e duração.

O OAC e o comportamento do CloudFront pertencem à fundação. A função e suas permissões específicas pertencem ao runtime Lambda.

Segredos não devem entrar em `tfvars` nem no state. Se forem necessários, usar SSM Parameter Store ou Secrets Manager e conceder acesso mínimo à role.

## Alterações da aplicação

Criar uma entrada Lambda sem duplicar domínio e casos de uso:

```text
src/Foton.Lambda
src/Foton.Infrastructure.S3/Quotes
```

O projeto Lambda reutiliza `Foton.Application` e `Foton.Domain`. A implementação `S3QuoteRepository` é selecionada no composition root da Lambda.

Cada orçamento deve ser um objeto independente:

```text
quotes/idempotent/<sha256-da-chave-de-idempotencia>.json
```

O JSON inclui versão do schema, ID, data UTC, dados recebidos e status. Não deve conter segredos ou dados derivados desnecessários.

### Idempotência

O frontend envia uma chave de idempotência por tentativa lógica. A Lambda:

1. valida a chave;
2. deriva uma chave S3 determinística;
3. reserva e persiste o orçamento como `Received` com `If-None-Match: *` antes de qualquer notificação;
4. somente o dono da reserva executa o notifier e atualiza o status com `If-Match` do ETag;
5. em repetição, lê o objeto existente e devolve a mesma resposta sem notificar novamente;
6. registra conflito quando o mesmo identificador chegar com conteúdo diferente.

### Compatibilidade HTTP

Manter:

- `POST /api/quotes`;
- `201 Created`;
- validações e mensagens atuais;
- `GET /health`;
- CORS para os dois domínios públicos.

Para Function URL protegida por OAC, requisições `PUT` e `POST` precisam enviar `x-amz-content-sha256` com o SHA-256 do corpo. Antes da implantação, o frontend deve calcular o hash dos mesmos bytes UTF-8 enviados, encaminhar o header pelo CloudFront e passar pelos testes de CORS.

Se essa abordagem não for confiável no navegador, usar API Gateway HTTP API. A Function URL não deve ser tornada pública para contornar o requisito.

## Critérios de entrada para a troca

- modularização aplicada sem recriação;
- fundação e runtime em states distintos;
- frontend ausente do state de runtime;
- `runtime_kind` validado e salvo como output;
- modo de manutenção testado;
- build Lambda reproduzível;
- imagem ECS imutável e disponível para recriação;
- testes unitários do repositório S3 e da idempotência;
- teste local do contrato HTTP;
- alarmes preparados;
- agendamentos fora do state resolvidos;
- procedimento de destroy testado em ambiente não produtivo;
- janela de indisponibilidade aprovada;
- RTO esperado documentado.

Backup, inventário, migração e reconciliação dos dados atuais do SQLite/S3 não são critérios de entrada.

## Fluxo ECS → Lambda

### Fase 1 — colocar a API em manutenção

1. Confirmar que o frontend continuará usando a fundação.
2. Alterar a fundação para `api_mode = "maintenance"`.
3. Gerar e revisar um plano que altere somente o comportamento da API no CloudFront.
4. Aplicar o plano salvo.
5. Aguardar a implantação da distribuição.
6. Confirmar frontend disponível e API em manutenção.

### Fase 2 — destruir ECS

Na raiz `runtime`, usando o `ecs.tfvars` que representa o state atual:

```text
terraform init       backend explícito
terraform state list
terraform validate
terraform plan       modo destroy + var-file explícito + plano salvo
terraform show       revisão humana
terraform apply      exatamente o plano salvo
terraform state list confirmação de state vazio
```

Exemplo:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform state list
terraform validate
terraform plan -destroy -var-file=ecs.tfvars -out=destroy-ecs.tfplan
terraform show destroy-ecs.tfplan
terraform apply destroy-ecs.tfplan
terraform state list
```

Critérios após o destroy:

- state de runtime vazio;
- nenhuma task, service ou cluster ECS do projeto;
- nenhum ALB ou target group do runtime;
- nenhuma VPC ou security group do runtime;
- nenhum bucket de persistência ECS;
- nenhum agendamento ou recurso órfão;
- fundação intacta.

### Fase 3 — provisionar Lambda

Somente depois de o state ficar vazio:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform validate
terraform plan -var-file=lambda.tfvars -out=create-lambda.tfplan
terraform show create-lambda.tfplan
terraform apply create-lambda.tfplan
terraform output
```

O segundo `init` é um checkpoint seguro e idempotente. Ele não seleciona a arquitetura; `runtime_kind` é definido no var-file e avaliado durante o plano.

Validar diretamente pela cadeia autorizada:

- `GET /health`;
- preflight CORS;
- `POST /api/quotes`;
- resposta `201`;
- JSON criado no prefixo esperado;
- retry com a mesma chave sem duplicação;
- logs sem dados pessoais desnecessários;
- alarmes;
- negação de acesso não autorizado;
- latência aquecida e cold start;
- negação de escrita fora do prefixo IAM.

### Fase 4 — conectar a Lambda ao CloudFront

1. Obter `api_origin` do state de runtime.
2. Configurar a fundação com o novo `api_origin`, cujo `kind` será `"lambda"`.
3. Manter manutenção durante a implantação.
4. Gerar e revisar um plano que altere apenas a origem e o comportamento da API.
5. Aplicar o plano salvo.
6. Aguardar a distribuição concluir a implantação.
7. Validar health e criar um orçamento controlado pelo domínio.
8. Retirar o modo de manutenção.
9. Confirmar que não há recursos ou custos de ECS.

## Fluxo Lambda → ECS

O retorno é um reprovisionamento completo e terá nova indisponibilidade.

### Fase 1 — colocar a API em manutenção

1. Alterar a fundação para `api_mode = "maintenance"`.
2. Aplicar o plano salvo.
3. Aguardar o CloudFront.
4. Confirmar frontend disponível e API em manutenção.

### Fase 2 — destruir Lambda

Na raiz `runtime`, usando `lambda.tfvars`:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform state list
terraform validate
terraform plan -destroy -var-file=lambda.tfvars -out=destroy-lambda.tfplan
terraform show destroy-lambda.tfplan
terraform apply destroy-lambda.tfplan
terraform state list
```

Confirmar ausência de:

- função e versões Lambda;
- Function URL ou integração equivalente;
- permissões de invocação do runtime;
- IAM específico;
- logs e alarmes específicos;
- bucket de persistência Lambda;
- recursos órfãos.

O state deve estar vazio e a fundação deve permanecer intacta.

### Fase 3 — provisionar ECS

Somente depois de o state ficar vazio:

```powershell
terraform init -backend-config=backend.hcl -reconfigure
terraform validate
terraform plan -var-file=ecs.tfvars -out=create-ecs.tfplan
terraform show create-ecs.tfplan
terraform apply create-ecs.tfplan
terraform output
```

Validar:

- VPC, sub-redes e security groups;
- ALB e target saudável;
- cluster, task definition e service ECS;
- imagem imutável correta;
- `GET /health`;
- preflight CORS;
- `POST /api/quotes`;
- resposta `201`;
- logs;
- agendamento, se habilitado.

### Fase 4 — conectar ECS ao CloudFront

1. Obter `api_origin` do state de runtime.
2. Configurar a fundação com o novo `api_origin`, cujo `kind` será `"alb"` e o domínio será o do ALB.
3. Manter manutenção durante a implantação.
4. Aplicar o plano salvo.
5. Aguardar o CloudFront.
6. Validar health e orçamento pelo domínio.
7. Retirar o modo de manutenção.
8. Confirmar que não há recursos ou custos da Lambda.

## Guardas operacionais

Todo fluxo de produção deve:

- permitir `destroy` apenas na raiz `runtime`;
- exigir backend config e var-file explícitos;
- confirmar conta AWS, região e chave do state;
- listar o state antes e depois do destroy;
- usar lock remoto;
- salvar e revisar planos de criação e destruição;
- aplicar exatamente o plano salvo;
- exigir state vazio antes da mudança de `runtime_kind`;
- preservar o bucket de state;
- preservar a fundação;
- manter imagem ECS e ZIP Lambda imutáveis e recuperáveis;
- registrar início, fim e duração da indisponibilidade;
- testar o contrato público depois de cada troca.

Bloquear a operação quando houver:

- backend, conta, região ou chave de state inesperados;
- recursos de fundação no plano de destroy;
- `destroy` e `create` no mesmo plano de troca;
- state não vazio para uma arquitetura diferente da solicitada;
- substituição de CloudFront, Route 53, ACM ou bucket do frontend;
- mudança não revisada de IAM;
- artefato mutável;
- plano sem arquivo de ambiente;
- uso de `-target` no fluxo normal;
- buckets de runtime que não possam ser esvaziados;
- recursos conhecidos fora do state.

Comandos manuais de state só são permitidos na etapa controlada de separação do frontend, com backup e procedimento revisado.

## Observabilidade e RTO

Após a ativação de qualquer runtime, monitorar:

- `5xx` do CloudFront;
- erros da aplicação;
- falhas de escrita S3;
- latência;
- volume de orçamentos;
- logs e alarmes;
- custos;
- recursos órfãos da arquitetura anterior.

Para Lambda, incluir throttling, duração e cold starts. Para ECS, incluir saúde do target group, tasks desejadas/em execução e eventos do service.

Não existe janela de retorno com o runtime anterior preservado. O RTO inclui:

- entrada em manutenção;
- destroy do runtime atual;
- provisionamento do runtime anterior;
- atualização do CloudFront;
- validação final.

Os dois fluxos devem ser ensaiados e medidos antes de considerar a reversibilidade operacional comprovada. Em 24/07/2026, ECS → Lambda foi executado; Lambda → ECS permanece como ensaio pendente.

## Critérios de conclusão integral

A evolução termina quando:

- a fundação administra CloudFront, Route 53, ACM, OACs e o frontend;
- o state de runtime não contém recursos persistentes;
- existe um único state de runtime reutilizável;
- `runtime_kind` aceita apenas `ecs` ou `lambda`;
- apenas um módulo de runtime é instanciado;
- a precondition Terraform e o wrapper operacional bloqueiam a troca direta com state ocupado;
- o frontend e os domínios permanecem disponíveis durante a troca;
- a API usa modo de manutenção enquanto não existe origem;
- ECS → Lambda foi ensaiado integralmente;
- Lambda → ECS foi ensaiado integralmente;
- o state fica vazio entre as arquiteturas;
- o domínio e o contrato HTTP permanecem iguais;
- os artefatos dos dois runtimes são reproduzíveis;
- os recursos e custos da arquitetura destruída deixam de existir;
- não há recursos órfãos ou com propriedade duplicada;
- o RTO dos dois caminhos está registrado.

## Riscos e decisões pendentes

- A troca causa indisponibilidade planejada da API.
- O retorno é mais lento que no modelo de coexistência porque exige reprovisionamento.
- A implantação do CloudFront faz parte do RTO e pode dominar o tempo de troca.
- A imagem ECS e o pacote Lambda precisam permanecer disponíveis ou ser reconstruíveis a partir de versões imutáveis mesmo quando o runtime estiver destruído.
- O caminho Lambda → ECS e seu RTO ainda precisam ser ensaiados ao vivo.
- Os alarmes existem, mas um ARN de SNS ainda precisa ser definido quando houver um canal operacional para notificações.
- Uma interrupção depois da reserva S3 e antes do status final preserva o orçamento como `Received`, mas retries não retomam o notifier. Antes de conectar um notifier com efeito externo, implementar lease/outbox e recuperação desse estado.
- Nome, telefone, e-mail e cidade são dados pessoais. Antes de existirem dados relevantes, região, retenção, acesso e transferência internacional precisam estar alinhados à LGPD e ao aviso de privacidade.
- Os buckets de dados são descartáveis somente enquanto essa premissa for válida. Quando dados reais precisarem sobreviver à troca, a persistência deverá sair do state de runtime e ganhar ciclo de vida próprio.
- S3 funciona para gravação por objeto e leitura por chave. Caso surjam filtros, atualizações frequentes, painel ou concorrência maior, reavaliar DynamoDB.

## Referências

- [Backend do Terraform](https://developer.hashicorp.com/terraform/language/backend)
- [Inicialização com `terraform init`](https://developer.hashicorp.com/terraform/cli/commands/init)
- [Planos de destruição](https://developer.hashicorp.com/terraform/cli/commands/destroy)
- [Composição de módulos](https://developer.hashicorp.com/terraform/language/modules/develop/composition)
- [Refatoração de módulos com `moved` blocks](https://developer.hashicorp.com/terraform/language/modules/develop/refactoring)
- [Separação e migração de states](https://developer.hashicorp.com/terraform/language/state/refactor)
- [CloudFront OAC para Lambda Function URL](https://docs.aws.amazon.com/AmazonCloudFront/latest/DeveloperGuide/private-content-restricting-access-to-lambda.html)
- [Autorização de Lambda Function URLs](https://docs.aws.amazon.com/lambda/latest/dg/urls-auth.html)
- [Funções Lambda com C#](https://docs.aws.amazon.com/lambda/latest/dg/lambda-csharp.html)
