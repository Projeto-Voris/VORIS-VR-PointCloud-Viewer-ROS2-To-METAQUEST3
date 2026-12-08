using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using System.Collections.Generic;
using UnityEngine.XR;
using TMPro;

public class PainelVRController : MonoBehaviour
{
    [Header("Navegação entre Abas")]
    public GameObject telaPrincipal;
    public GameObject telaAjustes;
    public Button btnAbaPrincipal;
    public Button btnAbaAjustes;

    [Header("Objetos da Cena (Camadas)")]
    public GameObject objetoMapaSLAM;        // Arraste: Map > SLAM
    public GameObject objetoDisparidade;     // Arraste: BLUEROV > SLAM (1)
    public GameObject objetoModeloROV;       // Arraste: BLUEROV > default

    [Header("Controles - Tela Principal")]
    public Toggle toggleSLAM;
    public Toggle toggleDisparidade;
    public Button btnPrimeiraPessoa;
    public Button btnTerceiraPessoa;
    public Button btnRecentralizar;        // Arraste: BtnRecentralizar

    [Header("Controles - Tela Ajustes")]
    public DisparityPointCloudRenderer scriptDisparidade; // Arraste: BLUEROV > SLAM (1)
    public Toggle toggleAcumular;
    public Toggle toggleModeloROV;
    public Slider sliderAmostragem;
    public TMP_Text labelAmostragem;         // Arraste: LabelAmostragem
    public Slider sliderTaxaHz;
    public TMP_Text labelTaxaHz;             // Arraste: LabelTaxaHz
    public Button botaoLimpar;

    [Header("Câmera e Posicionamento VR")]
    public Transform xrOrigin;               // Arraste: XR Origin (XR Rig)
    public Transform ancoraPrimeiraPessoa;   // Arraste: BLUEROV > DroneCamera
    public Transform alvoBLUEROV;            // Arraste: BLUEROV
    public Transform cameraCabecaVR;         // Arraste: XR Origin > Camera Offset > Main Camera
    public float distanciaTerceiraPessoa = 2.5f;
    public float alturaTerceiraPessoa = 1.2f;

    private bool emPrimeiraPessoa = false;
    private ActionBasedContinuousMoveProvider moveProvider;
    private bool botaoPressionadoAntes = false;

    void Start()
    {
        if (xrOrigin != null)
            moveProvider = xrOrigin.GetComponent<ActionBasedContinuousMoveProvider>();

        // Inicia na aba Principal e destaca botão da 3ª pessoa como modo inicial
        AbrirAbaPrincipal();
        AtualizarBotoesCamera();

        // Sincroniza o estado inicial dos Toggles com o que está ativo na cena
        if (toggleSLAM != null && objetoMapaSLAM != null)
        {
            toggleSLAM.isOn = objetoMapaSLAM.activeSelf;
            toggleSLAM.onValueChanged.AddListener(SetVisibilidadeSLAM);
        }

        if (toggleDisparidade != null && objetoDisparidade != null)
        {
            toggleDisparidade.isOn = objetoDisparidade.activeSelf;
            toggleDisparidade.onValueChanged.AddListener(SetVisibilidadeDisparidade);
        }

        if (toggleModeloROV != null && objetoModeloROV != null)
        {
            toggleModeloROV.isOn = objetoModeloROV.activeSelf;
            toggleModeloROV.onValueChanged.AddListener(SetVisibilidadeModeloROV);
        }

        // Botões de Abas e Câmera
        if (btnAbaPrincipal != null) btnAbaPrincipal.onClick.AddListener(AbrirAbaPrincipal);
        if (btnAbaAjustes != null) btnAbaAjustes.onClick.AddListener(AbrirAbaAjustes);
        if (btnPrimeiraPessoa != null) btnPrimeiraPessoa.onClick.AddListener(AtivarPrimeiraPessoa);
        if (btnTerceiraPessoa != null) btnTerceiraPessoa.onClick.AddListener(AtivarTerceiraPessoa);
        if (btnRecentralizar != null) btnRecentralizar.onClick.AddListener(RecentralizarVisao);

        // Controles da Nuvem de Disparidade
        if (scriptDisparidade != null)
        {
            if (toggleAcumular != null)
            {
                toggleAcumular.isOn = scriptDisparidade.acumularPontos;
                toggleAcumular.onValueChanged.AddListener(val => scriptDisparidade.acumularPontos = val);
            }

            if (sliderAmostragem != null)
            {
                sliderAmostragem.value = scriptDisparidade.passoAmostragem;
                AtualizarTextoAmostragem(sliderAmostragem.value);
                sliderAmostragem.onValueChanged.AddListener(val =>
                {
                    int passo = Mathf.RoundToInt(val);
                    scriptDisparidade.passoAmostragem = passo;
                    AtualizarTextoAmostragem(passo);
                });
            }

            if (sliderTaxaHz != null)
            {
                sliderTaxaHz.value = scriptDisparidade.taxaAtualizacaoHz;
                AtualizarTextoTaxaHz(sliderTaxaHz.value);
                sliderTaxaHz.onValueChanged.AddListener(val =>
                {
                    scriptDisparidade.taxaAtualizacaoHz = val;
                    AtualizarTextoTaxaHz(val);
                });
            }

            if (botaoLimpar != null)
            {
                botaoLimpar.onClick.AddListener(() =>
                    scriptDisparidade.SendMessage("LimparNuvem", SendMessageOptions.DontRequireReceiver));
            }
        }
        else
        {
            // Mesmo sem scriptDisparidade atribuído, atualiza os textos dos sliders
            if (sliderAmostragem != null)
            {
                AtualizarTextoAmostragem(sliderAmostragem.value);
                sliderAmostragem.onValueChanged.AddListener(AtualizarTextoAmostragem);
            }
            if (sliderTaxaHz != null)
            {
                AtualizarTextoTaxaHz(sliderTaxaHz.value);
                sliderTaxaHz.onValueChanged.AddListener(AtualizarTextoTaxaHz);
            }
        }
    }

    void Update()
    {
        var dispositivos = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, dispositivos);

        bool pressionadoAgora = false;
        foreach (var device in dispositivos)
        {
            if (device.TryGetFeatureValue(CommonUsages.primaryButton, out bool valor) && valor)
            {
                pressionadoAgora = true;
                break;
            }
        }

        if (pressionadoAgora && !botaoPressionadoAntes)
        {
            ReposicionarPainelNaFrente();
        }
        botaoPressionadoAntes = pressionadoAgora;
    }

    // --- Navegação ---
    public void AbrirAbaPrincipal()
    {
        if (telaPrincipal != null) telaPrincipal.SetActive(true);
        if (telaAjustes != null) telaAjustes.SetActive(false);
        if (btnAbaPrincipal != null) btnAbaPrincipal.interactable = false;
        if (btnAbaAjustes != null) btnAbaAjustes.interactable = true;
    }

    public void AbrirAbaAjustes()
    {
        if (telaPrincipal != null) telaPrincipal.SetActive(false);
        if (telaAjustes != null) telaAjustes.SetActive(true);
        if (btnAbaPrincipal != null) btnAbaPrincipal.interactable = true;
        if (btnAbaAjustes != null) btnAbaAjustes.interactable = false;
    }

    // --- Visibilidade das Camadas ---
    public void SetVisibilidadeSLAM(bool ativo)
    {
        if (objetoMapaSLAM != null) objetoMapaSLAM.SetActive(ativo);
    }

    public void SetVisibilidadeDisparidade(bool ativo)
    {
        if (objetoDisparidade != null) objetoDisparidade.SetActive(ativo);
    }

    public void SetVisibilidadeModeloROV(bool ativo)
    {
        if (objetoModeloROV != null)
            objetoModeloROV.SetActive(!emPrimeiraPessoa && ativo);
    }

    // --- Atualização dos Labels dos Sliders ---
    private void AtualizarTextoAmostragem(float valor)
    {
        if (labelAmostragem != null)
            labelAmostragem.text = $"Amostragem: {Mathf.RoundToInt(valor)}x";
    }

    private void AtualizarTextoTaxaHz(float valor)
    {
        if (labelTaxaHz != null)
            labelTaxaHz.text = $"Taxa: {Mathf.RoundToInt(valor)} Hz";
    }

    // --- Troca de Ponto de Vista (1ª e 3ª Pessoa) ---
    private void AtualizarBotoesCamera()
    {
        if (btnPrimeiraPessoa != null) btnPrimeiraPessoa.interactable = !emPrimeiraPessoa;
        if (btnTerceiraPessoa != null) btnTerceiraPessoa.interactable = emPrimeiraPessoa;
    }

    public void AtivarPrimeiraPessoa()
    {
        if (xrOrigin == null || ancoraPrimeiraPessoa == null)
        {
            Debug.LogWarning("XR Origin ou Ancora Primeira Pessoa não atribuídos no Inspector.");
            return;
        }

        emPrimeiraPessoa = true;
        AtualizarBotoesCamera();

        // Oculta a malha 3D do ROV para não bloquear a visão embarcada
        if (objetoModeloROV != null)
            objetoModeloROV.SetActive(false);

        // Desativa voo livre pelo joystick enquanto embarcado no ROV
        if (moveProvider != null) moveProvider.enabled = false;

        ReposicionarPainelNaFrente();
    }

    public void AtivarTerceiraPessoa()
    {
        if (xrOrigin == null) return;

        emPrimeiraPessoa = false;
        AtualizarBotoesCamera();

        // Restaura a malha 3D do ROV se o toggle estiver marcado
        if (objetoModeloROV != null && toggleModeloROV != null)
            objetoModeloROV.SetActive(toggleModeloROV.isOn);

        if (alvoBLUEROV != null)
        {
            Vector3 posicaoExterna = alvoBLUEROV.position
                                   - (alvoBLUEROV.forward * distanciaTerceiraPessoa)
                                   + (Vector3.up * alturaTerceiraPessoa);
            xrOrigin.position = posicaoExterna;
            xrOrigin.rotation = Quaternion.Euler(0f, alvoBLUEROV.eulerAngles.y, 0f);
        }

        // Reativa voo livre pelos joysticks do Quest 3
        if (moveProvider != null) moveProvider.enabled = true;

        ReposicionarPainelNaFrente();
    }

    public void RecentralizarVisao()
    {
        if (emPrimeiraPessoa)
            AtivarPrimeiraPessoa();
        else
            AtivarTerceiraPessoa();
    }

    void LateUpdate()
    {
        if (emPrimeiraPessoa && xrOrigin != null && ancoraPrimeiraPessoa != null)
        {
            xrOrigin.position = ancoraPrimeiraPessoa.position;
            // Mantém apenas a rotação horizontal (Yaw) para evitar enjoo no VR
            xrOrigin.rotation = Quaternion.Euler(0f, ancoraPrimeiraPessoa.eulerAngles.y, 0f);
        }
    }

    // Traz o painel para 1.2m à frente do olhar ao trocar de câmera ou apertar A/X
    public void ReposicionarPainelNaFrente()
    {
        if (cameraCabecaVR == null) return;

        Vector3 direcaoHorizontal = Vector3.ProjectOnPlane(cameraCabecaVR.forward, Vector3.up).normalized;
        if (direcaoHorizontal.sqrMagnitude < 0.01f) direcaoHorizontal = cameraCabecaVR.forward;

        transform.position = cameraCabecaVR.position + direcaoHorizontal * 1.2f;
        transform.rotation = Quaternion.LookRotation(direcaoHorizontal, Vector3.up);
    }
}