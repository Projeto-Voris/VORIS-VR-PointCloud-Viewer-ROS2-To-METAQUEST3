using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using System.Collections.Generic;
using UnityEngine.XR;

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

    [Header("Controles - Tela Ajustes (Opcional)")]
    public DisparityPointCloudRenderer scriptDisparidade; // Arraste: BLUEROV > SLAM (1)
    public Toggle toggleAcumular;
    public Toggle toggleModeloROV;
    public Slider sliderAmostragem;
    public Slider sliderTaxaHz;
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

    void Start()
    {
        if (xrOrigin != null)
            moveProvider = xrOrigin.GetComponent<ActionBasedContinuousMoveProvider>();

        // Inicia na aba Principal
        AbrirAbaPrincipal();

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
                sliderAmostragem.onValueChanged.AddListener(val => scriptDisparidade.passoAmostragem = Mathf.RoundToInt(val));
            }

            if (sliderTaxaHz != null)
            {
                sliderTaxaHz.value = scriptDisparidade.taxaAtualizacaoHz;
                sliderTaxaHz.onValueChanged.AddListener(val => scriptDisparidade.taxaAtualizacaoHz = val);
            }

            if (botaoLimpar != null)
            {
                botaoLimpar.onClick.AddListener(() => scriptDisparidade.SendMessage("LimparNuvem", SendMessageOptions.DontRequireReceiver));
            }
        }
    }

    private bool botaoPressionadoAntes = false;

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
    }

    public void AbrirAbaAjustes()
    {
        if (telaPrincipal != null) telaPrincipal.SetActive(false);
        if (telaAjustes != null) telaAjustes.SetActive(true);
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
        if (objetoModeloROV != null) objetoModeloROV.SetActive(ativo);
    }

    // --- Troca de Ponto de Vista (1ª e 3ª Pessoa) ---
    public void AtivarPrimeiraPessoa()
    {
        if (xrOrigin == null || ancoraPrimeiraPessoa == null)
        {
            Debug.LogWarning("XR Origin ou Ancora Primeira Pessoa não atribuídos no Inspector.");
            return;
        }

        emPrimeiraPessoa = true;

        // Desativa voo livre pelo joystick enquanto embarcado no ROV
        if (moveProvider != null) moveProvider.enabled = false;

        ReposicionarPainelNaFrente();
    }

    public void AtivarTerceiraPessoa()
    {
        if (xrOrigin == null) return;

        emPrimeiraPessoa = false;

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

    void LateUpdate()
    {
        if (emPrimeiraPessoa && xrOrigin != null && ancoraPrimeiraPessoa != null)
        {
            xrOrigin.position = ancoraPrimeiraPessoa.position;
            // Mantém apenas a rotação horizontal (Yaw) para evitar enjoo no VR
            xrOrigin.rotation = Quaternion.Euler(0f, ancoraPrimeiraPessoa.eulerAngles.y, 0f);
        }
    }

    // Traz o painel para 1.2m à frente do olhar ao trocar de câmera para não perdê-lo
    public void ReposicionarPainelNaFrente()
    {
        if (cameraCabecaVR == null) return;

        Vector3 direcaoHorizontal = Vector3.ProjectOnPlane(cameraCabecaVR.forward, Vector3.up).normalized;
        if (direcaoHorizontal.sqrMagnitude < 0.01f) direcaoHorizontal = cameraCabecaVR.forward;

        transform.position = cameraCabecaVR.position + direcaoHorizontal * 1.2f;
        transform.rotation = Quaternion.LookRotation(direcaoHorizontal, Vector3.up);
    }
}