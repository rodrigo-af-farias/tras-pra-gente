# DOCUMENTAÇÃO FUNCIONAL E INFRAESTRUTURA — Traz pra Gente

> Este documento é a fonte de verdade do funcionamento atual do aplicativo, regras de negócio, endpoints da API e infraestrutura em nuvem. Atualize-o sempre que uma funcionalidade ou fluxo for alterado.

---

## 1. Fluxos e Regras de Negócio do App

O **Traz pra Gente** suporta **3 tipos de pedidos** no mesmo fluxo ágil (máximo 3 toques):
1. **Para mim (`Minha lista`):** o usuário cria uma lista de compras pessoal (`DestinatarioId == SolicitanteId`). Não exige conexão prévia e aparece tanto em **"Pra eu trazer"** quanto em **"Meus pedidos"** para o usuário riscar no mercado.
2. **1-para-1 (Contato):** pedido enviado para um contato com conexão `Aceito` (`DestinatarioId != SolicitanteId`). Aparece em **"Meus pedidos"** do solicitante e em **"Pra eu trazer"** do destinatário.
3. **Grupo (ex: "Casa", "Churrasco"):** pedido enviado para um grupo do qual o solicitante é membro (`GrupoId != null`). Aparece em **"Meus pedidos"** do solicitante e em **"Pra eu trazer"** de todos os membros do grupo (inclusive do próprio criador).

---

## 2. As 5 Telas do Aplicativo Mobile (`.NET MAUI` — `.NET 10`)

1. **`LoginPage` (`Views/LoginPage.xaml` + `LoginViewModel`):**
   - **Android:** botão **Continuar com Google** (`GoogleSignInHelper` nativo -> troca `IdToken` no `FirebaseAuth.Instance`).
   - **iOS:** botão **Continuar com Apple** (`AppleSignInHelper` via `AppleSignInAuthenticator` + `OAuthProvider("apple.com")`) + **Continuar com Google**.
   - Ao autenticar, chama `POST /api/usuarios/sincronizar` (cria usuário e gera `CodigoContato` único no primeiro acesso), registra token FCM (`PushService`), conecta SignalR (`SignalRService`) e navega para `//HomePage`.
   - Ao reabrir o app com sessão ativa, `VerificarSessaoAsync` sincroniza automaticamente e vai direto para `//HomePage`.

2. **`HomePage` — "Radar do Dia" (`Views/HomePage.xaml` + `HomeViewModel`):**
   - **Aba `Pra eu trazer`:** chama `GET /api/pedidos/recebidos` (pedidos direcionados a mim — inclusive *"Para mim"* — ou a grupos dos quais participo).
   - **Aba `Meus pedidos`:** chama `GET /api/pedidos/enviados` (pedidos criados por mim).
   - Atualiza automaticamente ao vivo via SignalR (`NovoPedidoRecebido` e `StatusPedidoAtualizado`).
   - Botão superior **`👥 Contatos`** abre `ContatosPage`; botão fixo no rodapé **`+ Novo Traz pra Gente`** abre `NovoPedidoPage`; toque em qualquer card abre `MercadoPage`.

3. **`NovoPedidoPage` (`Views/NovoPedidoPage.xaml` + `NovoPedidoViewModel`):**
   - Seletor fixo **Para quem?** em 3 modos (**`Para mim`** | **`Contato`** | **`Grupo`**), com lista vertical compacta e busca rápida por nome quando houver 4 ou mais contatos/grupos (sem rolagem horizontal longa).
   - Campo de título opcional + input contínuo de itens (`Enter` adiciona e retorna foco automático) + quantidade/observação opcionais + chips de itens recorrentes (`Pão de sal`, `Leite`, `Café`, `Manteiga`, `Carvão`, `Gelo`, `Água`).
   - Botão verde **`Enviar Pedido`** chama `POST /api/pedidos` e retorna para `HomePage`.

4. **`MercadoPage` — Check-list ao vivo (`Views/MercadoPage.xaml` + `MercadoViewModel`):**
   - Conecta ao grupo SignalR `pedido:{pedidoId}` para sincronização instantânea entre solicitante e comprador.
   - Botão **`Tô indo / No mercado`**: registra o usuário atual em `PedidoCompradores` (em grupos, outros membros continuam podendo entrar como compradores simultaneamente), exibe `"Fulano está comprando"` / `"Fulano e Ciclano estão comprando"` no cabeçalho e na Home, e envia SignalR + Push FCM.
   - Linhas grandes (`MinimumHeightRequest="68"`) para uso com uma mão: **1 toque** risca/desrisca o item (`Comprado`, exibindo `"Comprado por Fulano"`) e **Não tinha** marca `EmFalta = true`; ambos enviam SignalR + Push FCM agrupado por pedido (`Tag` no Android). Ao desbloquear o celular (`OnResume`) ou reconectar o SignalR (`Reconnected`), o app recarrega automaticamente o estado atualizado do banco.
   - Botão **`Finalizar`** (visível apenas após clicar em **`Tô indo / No mercado`**): em listas 1-para-1 ou *"Para mim"* conclui o pedido (`Concluido`); em **grupos**, conclui apenas a parte do usuário atual (mantendo o pedido aberto se ainda houver itens pendentes, ou encerrando para todos automaticamente quando todos os itens estiverem resolvidos). Em grupos, itens já comprados não exibem botão de exclusão.
   - Botão **`Abandonar compra`** (visível em qualquer tipo de pedido enquanto o usuário estiver comprando): remove o usuário da lista de compradores ativos sem encerrar o pedido (volta para `Aberto` se não houver outro comprador) e notifica os demais participantes.
   - Botão **`Cancelar pedido`** (visível apenas para o criador do pedido enquanto ativo): encerra o pedido com status `Cancelado`, remove das listas ativas e notifica os demais participantes.
   - Botão **`Não posso ir`** (exibido apenas para o destinatário em pedidos 1-para-1 ativos): abre prompt opcional de motivo (`MotivoRecusa`, até 240 caracteres), muda status para `Recusado` (envia SignalR + Push FCM `pedido_recusado` ao solicitante), remove das listas ativas e retorna. Em pedidos recusados, exibe o motivo no cabeçalho em modo leitura.

5. **`ContatosPage` ("Contatos e Grupos" — `Views/ContatosPage.xaml` + `ContatosViewModel`) — organizada em 3 abas:**
   - **Aba `Contatos`:** lista de **Solicitações Pendentes** (com botões **Aceitar** / **Recusar**) e lista de **Contatos Conectados** (com botão **Remover** + confirmação que desfaz o vínculo dos dois lados via `DELETE /api/conexoes/{id}`).
   - **Aba `Grupos`:** criação de novos grupos (botão **Criar Grupo**) e listagem de **Meus Grupos**; tocar em um grupo abre `GrupoDetalhePage` (renomear grupo, adicionar/remover contatos, sair do grupo ou excluir grupo).
   - **Aba `Convidar`:** cartão verde com `CodigoContato` + **Copiar código**, **Copiar link (48h)**, **Enviar link no WhatsApp** (uso único, 48h), **Revogar links ativos** e campo manual para adicionar contato por código.
   - **Regra obrigatória de segurança:** todo pedido de conexão — seja por código manual ou por link — entra como **`Pendente`** e exige aceite explícito de quem recebeu o pedido.

6. **`PerfilPage` — "Minha Conta" (`Views/PerfilPage.xaml` + `PerfilViewModel`):**
   - Acessível tocando no nome do usuário no cabeçalho da `HomePage`.
   - Exibe nome, e-mail, `CodigoContato` (com cópia rápida) e plano (`Free`/`Pro`).
   - Seletor de **Aparência** (`Automático` / `Claro` / `Escuro`), persistido via `ThemeService` (`Preferences`) e aplicado automaticamente na abertura do app.
   - Atalho para **Histórico de compras** (`HistoricoPage`) e botão **Sair da conta** (`SignOutAsync` + desconexão do SignalR).

7. **`HistoricoPage` (`Views/HistoricoPage.xaml` + `HistoricoViewModel`):**
   - Consulta `GET /api/pedidos/recebidos?incluirConcluidos=true` e `GET /api/pedidos/enviados?incluirConcluidos=true`, filtra `StatusPedido.Concluido` e `StatusPedido.Recusado`, deduplica (para listas *"Para mim"*) e ordena por `ConcluidoEm` mais recente.
   - Exibe status e motivo da recusa (quando houver); tocar em qualquer item abre a `MercadoPage` em modo leitura.

---

## 3. Backend API (`TrazPraGente.Api` — `.NET 10`)

- **Segurança SaaS Multi-Tenant:**
  - Todos os endpoints de negócio exigem `[Authorize]` com JWT validado pelo Firebase (`https://securetoken.google.com/traz-pra-gente`).
  - `ICurrentUserService` resolve o usuário exclusivamente pela claim `user_id`/`sub` do JWT.
  - Rate Limiting nativo (.NET 10): **100 req/min** por usuário autenticado (ou IP em rotas anônimas), retornando `429 Too Many Requests`.
- **Endpoints Principais:**
  - `GET /health` *(anônimo)*: retorna status da API e testa conectividade real com o banco via `CanConnectAsync()`.
  - `GET /convite/{token}` *(anônimo)*: página HTML leve de convite que redireciona para o Deep Link `trazpragente://convite?token={token}` (Android `MainActivity` + iOS `Info.plist`/`AppDelegate`).
  - `UsuariosController` (`/api/usuarios`): `POST sincronizar`, `GET me`, `PUT me/fcm-token`, `POST me/testar-push`.
  - `ConexoesController` (`/api/conexoes`): `GET`, `POST solicitar`, `PUT {id}/responder`, `DELETE {id}`, `POST convites-link`, `GET convites-link/{token}`, `POST convites-link/{token}/solicitar`, `DELETE convites-link`.
  - `GruposController` (`/api/grupos`): `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/membros`, `DELETE {id}/membros/{usuarioId}`.
  - `PedidosController` (`/api/pedidos`): `POST`, `GET recebidos`, `GET enviados`, `GET {id}`, `PATCH {id}/status`, `POST {pedidoId}/itens`, `DELETE {pedidoId}/itens/{itemId}`, `PATCH {pedidoId}/itens/{itemId}`.
- **Tempo Real & Push:**
  - Hub SignalR self-hosted: `/hubs/pedidos` (`EntrarNoPedido`, `SairDoPedido`; eventos `ItemAtualizado`, `StatusPedidoAtualizado`, `NovoPedidoRecebido`).
  - Push FCM (`FcmPushService`): dispara notificações em `novo_pedido`, `no_mercado`, `item_comprado`, `item_em_falta` (agrupadas por `Tag` do pedido no Android), `compra_parcial`, `pedido_concluido`, `pedido_recusado` e `solicitacao_conexao`, limpando tokens expirados automaticamente.

---

## 4. Infraestrutura em Produção (Orçamento Zero / Free Tier)

| Componente | Serviço / Plano | Identificador / Configuração |
| :--- | :--- | :--- |
| **Banco de Dados** | Azure SQL Database (**Free Offer**, `Overage billing: Disabled` / Auto-pause) | Servidor: `sql-trazpragente-prd` (`Brazil South`) / Banco: `traz-pra-gente` |
| **API + SignalR** | Azure App Service (**Free F1**, Linux, `.NET 10 LTS`) | App: `api-trazpragente-prd` — `https://api-trazpragente-prd-h5bgfga2d5hcaff8.westus2-01.azurewebsites.net` |
| **Segredos no Azure** | App Service > Environment variables | `ConnectionStrings:DefaultConnection` (`SQLAzure`), `Firebase__ProjectId` (`traz-pra-gente`), `Firebase__CredentialsJson` (Base64 da Service Account) |
| **Auth + Push** | Firebase (**Plano Spark Gratuito**) | Projeto: `traz-pra-gente` / Pacote Android & Bundle iOS: `com.trazpragente.app` |
| **CI/CD API** | GitHub Actions (OIDC, `SCM Basic Auth: Off`) | `.github/workflows/main_api-trazpragente-prd.yml` (deploy automático na `main`) |
| **CI/CD Mobile** | GitHub Actions | `.github/workflows/build-maui.yml` (Android automático em `ubuntu-latest`; iOS sob demanda em `macos-latest`) |

> **Resiliência Free Tier no App Mobile:** `HttpClient.Timeout` configurado em **75 segundos** com **1 retry automático** em erros transitórios de socket (`ApiService.cs`), absorvendo o tempo de *cold start* do Azure App Service F1 e do Azure SQL Serverless.
