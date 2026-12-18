# ROADMAP DE DESENVOLVIMENTO — Traz pra Gente (MVP)

Marque os itens com `[x]` conforme forem concluídos.

## Fase 1: Estrutura da Solution e Camada Compartilhada (`Shared`)
- [x] Criar `TrazPraGente.sln` com os projetos `TrazPraGente.App` (.NET MAUI), `TrazPraGente.Api` (ASP.NET Core Web API) e `TrazPraGente.Shared` (Class Library).
- [x] Configurar referências de projeto (`App -> Shared` e `Api -> Shared`).
- [x] Criar Enums em `TrazPraGente.Shared/Enums`: `StatusPedido`, `StatusConexao`, `PlanoUsuario`.
- [x] Criar DTOs em `TrazPraGente.Shared/DTOs`: `UsuarioDto`, `ConexaoDto`, `GrupoDto`, `CriarPedidoRequest`, `PedidoResponse`, `PedidoItemDto`, `AtualizarStatusItemRequest`.

## Fase 2: Backend API, Banco de Dados e Segurança SaaS (`Api`)
- [x] Instalar pacotes NuGet: `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Tools`, `FirebaseAdmin`, `Microsoft.AspNetCore.Authentication.JwtBearer`.
- [x] Criar Entidades em `TrazPraGente.Api/Entities` conforme `CONTEXTO_PROJETO.md` com índices nas chaves estrangeiras (`SolicitanteId`, `DestinatarioId`, `GrupoId`, `Status`).
- [x] Configurar `AppDbContext` e criar a Migration inicial (`InitialCreate`).
- [x] Configurar autenticação JWT validando tokens do Firebase Auth e criar middleware/helper para extrair `UsuarioId` atual.
- [x] Implementar Controllers:
  - [x] `UsuariosController` (sincronizar perfil pós-login Firebase, gerar `CodigoContato` único, atualizar `FcmToken`).
  - [x] `ConexoesController` (enviar pedido de conexão por `CodigoContato`, aceitar/recusar, listar contatos).
  - [x] `GruposController` (criar grupo ex: "Casa", adicionar/remover membros, listar grupos).
  - [x] `PedidosController` (criar pedido para contato ou grupo, listar "Pra eu trazer" e "Meus pedidos", atualizar status do pedido, marcar item como `Comprado` ou `EmFalta`).

## Fase 3: Tempo Real (SignalR) e Notificações Push (FCM)
- [x] Criar `PedidoHub` (SignalR) na API para notificar em tempo real quando um item é riscado/marcado em falta ou quando o comprador clica em "No mercado".
- [x] Implementar `FcmPushService` usando `FirebaseAdmin.Messaging` para enviar push notifications ao criar pedido, entrar no mercado e finalizar compra.

## Fase 4: Aplicativo Mobile .NET MAUI (`App`)
- [x] Instalar pacotes NuGet: `CommunityToolkit.Mvvm`, `CommunityToolkit.Maui`, `Microsoft.AspNetCore.SignalR.Client`, `Plugin.Firebase.Auth`, `Plugin.Firebase.CloudMessaging`.
- [x] Configurar `MauiProgram.cs` com injeção de dependência para Services, ViewModels e Pages.
- [x] Implementar `FirebaseAuthService` (Google no Android; Apple + Google no iOS) e `ApiService` (injetando Bearer Token automaticamente via `DelegatingHandler`).
- [x] Implementar `SignalRService` para escutar atualizações ao vivo dos pedidos.
- [x] Construir as 5 telas em XAML + ViewModels:
  - [x] `LoginPage`
  - [x] `HomePage` (Abas "Pra eu trazer" e "Meus pedidos" + botão flutuante `+ Novo Traz pra Gente`)
  - [x] `NovoPedidoPage` (Seleção rápida contato/grupo, chips de título, input contínuo de itens + histórico recorrente)
  - [x] `MercadoPage` (Botão "No mercado", check-list gigante 1 toque, botão "Não tinha", finalizar compra)
  - [x] `ContatosPage` (Compartilhar código no WhatsApp, buscar código, gerenciar grupos)

## Fase 5: CI/CD e Preparação para Lojas
- [x] Validar workflow `.github/workflows/build-maui.yml` (build Android automático e iOS manual).
- [x] Preparar placeholders de configuração (`google-services.json` para Android e `GoogleService-Info.plist` para iOS).
