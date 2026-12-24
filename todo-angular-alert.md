# Alertas de dependências do Angular

## Atualização em 24/12/2026

A auditoria mais recente, anterior à correção, identificou **68 alertas** no conjunto de dependências: 6 críticos, 36 altos, 23 moderados e 3 baixos. Na verificação somente das dependências de produção, foram reportados 12 alertas: 1 crítico, 6 altos e 5 moderados. Os números se referem às entradas reportadas pelo npm audit e podem incluir dependências relacionadas ao mesmo aviso.

A correção foi implementada e publicada no commit `149833a`:

- Atualização do Angular 20 para o Angular 22, passando pela versão 21 e aplicando as migrações.
- Atualização do TypeScript e uso das versões corrigidas de `http-proxy-middleware` e `terser` por meio de overrides.
- Após uma instalação limpa com `npm ci`, tanto `npm audit` quanto `npm audit --omit=dev` retornaram **zero vulnerabilidades**.
- O build de produção passou; o formulário foi testado localmente e, após a publicação, um orçamento de teste foi salvo e o e-mail foi recebido.
- O comando de testes automatizados do frontend ainda não executa: falta `karma-jasmine` e não havia arquivos de teste `.spec.ts` no projeto. A configuração da suíte de testes permanece pendente.

Os resultados de auditoria mudam com o tempo; execute `npm audit` novamente antes de novas atualizações. O diagnóstico abaixo é **histórico** e não descreve o estado após a correção.

---

# TODO — Alertas de dependências do Angular

Data do diagnóstico: 27/07/2026.

## Situação atual

O comando `npm audit` executado em `apps/web` reportou:

- 19 pacotes vulneráveis;
- 8 alertas de severidade alta;
- 7 alertas de severidade moderada;
- 4 alertas de severidade baixa;
- 0 alertas críticos.

O comando abaixo não encontrou vulnerabilidades nas dependências usadas em produção:

```powershell
npm audit --omit=dev
```

Portanto, os alertas conhecidos estão concentrados nas ferramentas de desenvolvimento, compilação e servidor local. O frontend publicado é estático e não envia essas ferramentas ao navegador.

## Dependências diretas envolvidas

- `@angular-devkit/build-angular` — alta;
- `@angular/cli` — moderada;
- `@angular/compiler-cli` — baixa.

## Dependências transitivas envolvidas

- `@angular/build`;
- `@babel/core`;
- `@hono/node-server`;
- `@modelcontextprotocol/sdk`;
- `body-parser`;
- `brace-expansion`;
- `esbuild`;
- `fast-uri`;
- `http-proxy-middleware`;
- `piscina`;
- `postcss`;
- `sockjs`;
- `tar`;
- `uuid`;
- `vite`;
- `webpack-dev-server`.

## Riscos relatados

- leitura indevida de arquivos durante builds;
- travamento por consumo excessivo de memória ou recursão;
- manipulação de caminhos e servidores locais no Windows;
- falhas de proxy e roteamento durante o desenvolvimento;
- exposição de código por servidores de desenvolvimento;
- possível execução de código no processo de build em condições específicas.

## Plano de correção

1. Criar uma branch ou commit exclusivo para a atualização.
2. Reproduzir o diagnóstico antes de alterar versões:

   ```powershell
   cd apps/web
   npm ci
   npm audit
   npm audit --omit=dev
   npm outdated
   ```

3. Consultar as versões corrigidas disponíveis no momento da manutenção.
4. Manter os pacotes Angular em versões compatíveis entre si.
5. Priorizar atualizações patch/minor do Angular 20 antes de considerar uma migração principal.
6. Avaliar separadamente o alerta do `@angular/cli`, pois o relatório de 27/07/2026 sugeria uma versão principal diferente.
7. Não executar `npm audit fix --force` sem revisar previamente todas as alterações propostas.
8. Após atualizar, executar:

   ```powershell
   npm ci
   npm audit
   npm audit --omit=dev
   npm run build
   npm test -- --watch=false
   ```

9. Fazer uma verificação visual local do cabeçalho, formulário e navegação.
10. Publicar somente após revisar o diff e confirmar que não houve migração incompatível.

## Critérios de aceite

- build Angular concluído sem erros;
- testes concluídos com sucesso;
- nenhuma vulnerabilidade conhecida nas dependências de produção;
- alertas de desenvolvimento eliminados ou documentados com justificativa;
- nenhuma atualização principal aplicada implicitamente;
- site validado visualmente antes da publicação;
- correção registrada em commit separado.

## Observação

Os números e versões sugeridas pelo `npm audit` podem mudar. O relatório deve ser executado novamente no dia da correção, usando o registro npm atualizado.
