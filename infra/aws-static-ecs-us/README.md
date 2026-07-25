# Foton — runtime ECS histórico em `us-east-1`

Esta raiz foi desativada em 24/07/2026. O frontend foi transferido para `../environments/prod/foundation`; ECS, ALB, VPC, logs e bucket SQLite foram destruídos; o state `us-runtime` foi reutilizado por `../environments/prod/runtime` com `runtime_kind = "lambda"`.

## State

```text
foton-ev/prod/us-runtime/terraform.tfstate
```

Não execute `plan`, `apply` ou `destroy` aqui: esta pasta aponta para a mesma chave remota da raiz ativa. Uma validação de variável falha por padrão e mantém esta raiz em quarentena; não habilite o override contra a chave de produção. Para reprovisionar ECS, siga o fluxo controlado em [environments/prod/runtime](../environments/prod/runtime/README.md) usando o módulo `backend-ecs`.
