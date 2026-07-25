# Foton — camada global histórica

Esta raiz foi substituída em 24/07/2026 por `../environments/prod/foundation`. Os mesmos recursos foram adotados via `moved` blocks:

- distribuição e Origin Access Control do CloudFront;
- zona e registros do Route 53;
- certificado ACM do CloudFront em `us-east-1`;
- origens ativas do frontend e da API.

Não execute `plan`, `apply` ou `destroy` nesta pasta: ela aponta para a mesma chave remota da foundation ativa. Uma validação de variável falha por padrão e mantém esta raiz em quarentena; não habilite o override contra a chave de produção.

## State

```text
foton-ev/prod/global-edge/terraform.tfstate
```

A operação atual está documentada em [environments/prod/foundation](../environments/prod/foundation/README.md). Nunca execute `terraform destroy` na foundation.
