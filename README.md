# Metavibora Tools

Plugin BepInEx IL2CPP para Among Us.

## Recursos

- **Bloco de notas:** botão no canto superior direito. A janela permite escrever, salvar e fechar. O conteúdo é salvo em `BepInEx/config/metavibora-notes.txt`.
- **Contador de tarefas:** mostra tarefas concluídas e o total do jogador local no HUD.

As mecânicas antigas de Viper, troca de impostor e transformação foram removidas.

## Compatibilidade e compilação

A versão 3.1.0 resolve a classe gráfica pelo assembly `UnityEngine.IMGUIModule` e desenha a janela diretamente em `OnGUI`, sem depender do callback refletido de `GUI.Window`. A leitura do jogador local aceita propriedades ou campos e a lista de tarefas aceita contagem por `Count` ou `Length`.

Para compilar contra a versão exata instalada do Among Us, coloque no diretório do projeto as DLLs atuais geradas pelo BepInEx:

- `BepInEx/interop/Assembly-CSharp.dll`
- `BepInEx/interop/Il2Cppmscorlib.dll`
- `BepInEx/interop/UnityEngine.CoreModule.dll`

O projeto prioriza essas referências quando a pasta existe. As referências BepInEx/Il2CppInterop/Harmony também precisam corresponder à instalação usada.

**Importante:** o ZIP de diagnóstico fornecido contém as DLLs de interop do jogo, mas não inclui `BepInEx.Core.dll`, `BepInEx.Unity.IL2CPP.dll`, `0Harmony.dll` ou `Il2CppInterop.Runtime.dll`. Portanto, não é possível afirmar que a compilação do GitHub esteja usando o conjunto completo exato do aparelho até essas quatro bibliotecas também serem fornecidas. Sem elas, o workflow usa as referências de fallback versionadas no repositório e avisa sobre essa limitação.

## Instalação

1. Use uma instalação BepInEx IL2CPP compatível com a versão do Among Us.
2. Remova cópias antigas de `Metavibora.dll` da pasta `BepInEx/plugins/`.
3. Copie a nova `Metavibora.dll` para `BepInEx/plugins/`.
4. Inicie o jogo e confira `BepInEx/LogOutput.log`.

A compilação confirma que o código gera a DLL; a validação final da interface e do contador precisa ser feita dentro de uma partida no aparelho.
