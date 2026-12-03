# Metavibora Tools

Plugin BepInEx IL2CPP para Among Us.

## Recursos

- **Bloco de notas:** botão no canto superior direito; permite escrever, salvar e fechar. O texto fica em `BepInEx/config/metavibora-notes.txt`.
- **Contador de tarefas:** mostra o progresso do jogador local quando a lista de tarefas estiver disponível.

As funções antigas de Viper, troca de impostor e transformação não fazem parte desta versão.

## Referências para compilação

O projeto reconhece os dois layouts de diretório:

- DLLs do BepInEx em `core/` ou na raiz.
- DLLs geradas do jogo em `interop/`, `BepInEx/interop/` ou na raiz.

O plugin resolve `UnityEngine.GUI` em tempo de execução no assembly `UnityEngine.IMGUIModule`, para não exigir que essa DLL esteja versionada no repositório de compilação.

## Instalação

1. Faça uma cópia de segurança da DLL antiga.
2. Remova cópias antigas/duplicadas de `Metavibora.dll` da pasta `BepInEx/plugins/`.
3. Copie a nova DLL para `BepInEx/plugins/`.
4. Inicie o jogo e confira `BepInEx/LogOutput.log`.

Uma compilação bem-sucedida confirma que a DLL foi gerada com as referências disponíveis no repositório. A confirmação final de que a interface aparece e de que o contador lê as tarefas exige testar a DLL dentro do jogo.
