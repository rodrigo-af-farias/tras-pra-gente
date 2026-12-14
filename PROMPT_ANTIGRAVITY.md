# PROMPT INICIAL PARA O GOOGLE ANTIGRAVITY

Copie e cole o texto abaixo no chat do **Google Antigravity** assim que abrir a pasta do projeto:

---

Olá! Vamos iniciar o desenvolvimento do SaaS **"Traz pra Gente"**.

Antes de escrever qualquer código, leia atentamente os arquivos que estão na raiz deste workspace:
1. `CONTEXTO_PROJETO.md` (arquitetura completa, stack gratuita, modelagem de banco e fluxo das 5 telas)
2. `AGENTS.md` (regras obrigatórias de arquitetura, segurança SaaS multi-tenant e padrões de código)
3. `ROADMAP_FASES.md` (nosso plano de execução dividido em 5 fases)

**Sua primeira tarefa (Fase 1):**
1. Verifique se o SDK do .NET e os workloads do .NET MAUI estão instalados no ambiente.
2. Crie a Solution `TrazPraGente.sln` na raiz com os 3 projetos:
   - `TrazPraGente.App` (.NET MAUI)
   - `TrazPraGente.Api` (ASP.NET Core Web API)
   - `TrazPraGente.Shared` (Class Library)
3. Configure as referências entre os projetos (`App -> Shared` e `Api -> Shared`).
4. Implemente todos os **Enums** e **DTOs** iniciais dentro de `TrazPraGente.Shared` para cobrir usuários, conexões de amigos, grupos ("Casa", "Churrasco"), criação de pedidos e atualização de itens em tempo real.
5. Ao finalizar a Fase 1, atualize os checkboxes no arquivo `ROADMAP_FASES.md`, valide se a solução compila (`dotnet build TrazPraGente.Shared` e `TrazPraGente.Api`) e me apresente um resumo curto antes de iniciarmos a Fase 2.
