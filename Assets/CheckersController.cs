using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class CheckersController : MonoBehaviour
{
    public GameObject cellPrefab;     
    public Transform boardTransform;  
    public TextMeshProUGUI turnText;  
    public GameObject piecePrefab; 

    public Color lightColor = new Color(0.9f, 0.85f, 0.8f); 
    public Color darkColor = new Color(0.3f, 0.2f, 0.1f);   
    public Color playerOneColor = Color.white; 
    public Color playerTwoColor = Color.red;   
    public Color highlightColor = new Color(0.4f, 1.0f, 0.4f); 

    private const int boardSize = 8;  
    private GameObject[,] boardGrid = new GameObject[boardSize, boardSize];
    private int[,] pieceMatrix = new int[boardSize, boardSize];

    private int activePlayer = 1; 
    private Vector2Int selectedCoordinates = new Vector2Int(-1, -1);
    private List<Vector2Int> availableMoves = new List<Vector2Int>();
    private Dictionary<Vector2Int, Vector2Int> validJumpsMap = new Dictionary<Vector2Int, Vector2Int>();
    
    private bool forcedJumpMode = false;
    private bool isChainJumping = false;
    private bool isGameOver = false; 

    void Start()
    {
        GenerateBoard();
        forcedJumpMode = CheckBoardForMandatoryJumps();
        UpdateTurnDisplay();
    }

    void GenerateBoard()
    {
        for (int y = 0; y < boardSize; y++)
        {
            for (int x = 0; x < boardSize; x++)
            {
                GameObject cell = Instantiate(cellPrefab, boardTransform);
                cell.name = "Cell_" + x + "_" + y;

                Image cellImage = cell.GetComponent<Image>();
                bool isDark = ((x + y) % 2 != 0);
                cellImage.color = isDark ? darkColor : lightColor;

                boardGrid[x, y] = cell;

                int currentX = x;
                int currentY = y;
                cell.GetComponent<Button>().onClick.AddListener(() => OnCellSelected(currentX, currentY));

                if (isDark)
                {
                    if (y < 3)
                        SpawnPieceData(currentX, currentY, 1, playerOneColor, cell.transform);
                    else if (y > 4)
                        SpawnPieceData(currentX, currentY, 2, playerTwoColor, cell.transform);
                    else
                        pieceMatrix[currentX, currentY] = 0;
                }
                else
                {
                    pieceMatrix[currentX, currentY] = 0;
                }
            }
        }
    }

    void SpawnPieceData(int x, int y, int playerID, Color pieceColor, Transform cellParent)
    {
        pieceMatrix[x, y] = playerID;
        GameObject newPiece = Instantiate(piecePrefab, cellParent);
        newPiece.name = "Piece_" + x + "_" + y;

        Image pieceImage = newPiece.GetComponent<Image>();
        if (pieceImage != null) pieceImage.color = pieceColor;
    }

    void OnCellSelected(int x, int y)
    {
        if (isGameOver) return; 

        if (isChainJumping)
        {
            if (availableMoves.Contains(new Vector2Int(x, y)))
            {
                ExecuteMovePiece(selectedCoordinates.x, selectedCoordinates.y, x, y);
                ProcessMoveEnding(x, y, true);
            }
            return;
        }

        if (IsCurrentPlayerPiece(pieceMatrix[x, y]))
        {
            if (forcedJumpMode && !CanPieceJump(x, y)) return; 

            ClearHighlightedMoves();
            selectedCoordinates = new Vector2Int(x, y);

            if (forcedJumpMode)
                CalculateJumpsForPiece(x, y);
            else
                CalculateDiagonalMoves(x, y);

            ApplyHighlights();
        }
        else if (selectedCoordinates.x != -1 && availableMoves.Contains(new Vector2Int(x, y)))
        {
            bool wasJump = forcedJumpMode;
            ExecuteMovePiece(selectedCoordinates.x, selectedCoordinates.y, x, y);
            ProcessMoveEnding(x, y, wasJump);
        }
    }

    void CalculateDiagonalMoves(int x, int y)
    {
        availableMoves.Clear();
        bool isKing = (pieceMatrix[x, y] == 3 || pieceMatrix[x, y] == 4);

        List<int> directionsY = new List<int>();
        if (isKing) { directionsY.Add(1); directionsY.Add(-1); }
        else { directionsY.Add((pieceMatrix[x, y] == 1) ? 1 : -1); }

        int[] directionsX = { -1, 1 };

        foreach (int dirY in directionsY)
        {
            foreach (int dirX in directionsX)
            {
                int targetX = x + dirX;
                int targetY = y + dirY;

                if (targetX >= 0 && targetX < boardSize && targetY >= 0 && targetY < boardSize)
                {
                    if (pieceMatrix[targetX, targetY] == 0)
                        availableMoves.Add(new Vector2Int(targetX, targetY));
                }
            }
        }
    }

    void CalculateJumpsForPiece(int x, int y)
    {
        availableMoves.Clear();
        validJumpsMap.Clear();
        bool isKing = (pieceMatrix[x, y] == 3 || pieceMatrix[x, y] == 4);

        List<int> directionsY = new List<int>();
        if (isKing) { directionsY.Add(1); directionsY.Add(-1); }
        else { directionsY.Add((IsPlayerOne(pieceMatrix[x, y])) ? 1 : -1); }

        int[] directionsX = { -1, 1 };

        foreach (int dirY in directionsY)
        {
            foreach (int dirX in directionsX)
            {
                int enemyX = x + dirX;
                int enemyY = y + dirY;
                int landX = x + (dirX * 2);
                int landY = y + (dirY * 2);

                if (landX >= 0 && landX < boardSize && landY >= 0 && landY < boardSize)
                {
                    if (IsOpponent(pieceMatrix[enemyX, enemyY]) && pieceMatrix[landX, landY] == 0)
                    {
                        Vector2Int landPos = new Vector2Int(landX, landY);
                        availableMoves.Add(landPos);
                        validJumpsMap[landPos] = new Vector2Int(enemyX, enemyY);
                    }
                }
            }
        }
    }

    bool CheckBoardForMandatoryJumps()
    {
        for (int y = 0; y < boardSize; y++)
        {
            for (int x = 0; x < boardSize; x++)
            {
                if (IsCurrentPlayerPiece(pieceMatrix[x, y]) && CanPieceJump(x, y))
                    return true;
            }
        }
        return false;
    }

    bool CanPieceJump(int x, int y)
    {
        bool isKing = (pieceMatrix[x, y] == 3 || pieceMatrix[x, y] == 4);
        List<int> directionsY = new List<int>();
        if (isKing) { directionsY.Add(1); directionsY.Add(-1); }
        else { directionsY.Add((IsPlayerOne(pieceMatrix[x, y])) ? 1 : -1); }
        int[] directionsX = { -1, 1 };

        foreach (int dirY in directionsY)
        {
            foreach (int dirX in directionsX)
            {
                int enemyX = x + dirX;
                int enemyY = y + dirY;
                int landX = x + (dirX * 2);
                int landY = y + (dirY * 2);

                if (landX >= 0 && landX < boardSize && landY >= 0 && landY < boardSize)
                {
                    if (IsOpponent(pieceMatrix[enemyX, enemyY]) && pieceMatrix[landX, landY] == 0)
                        return true;
                }
            }
        }
        return false;
    }

    void ProcessMoveEnding(int newX, int newY, bool wasJump)
    {
        ClearHighlightedMoves();

        if (wasJump)
        {
            Vector2Int landPos = new Vector2Int(newX, newY);
            if (validJumpsMap.ContainsKey(landPos))
            {
                Vector2Int victim = validJumpsMap[landPos];
                pieceMatrix[victim.x, victim.y] = 0;

                foreach (Transform child in boardGrid[victim.x, victim.y].transform)
                {
                    if (child.name.StartsWith("Piece_")) Destroy(child.gameObject);
                }
            }

            if (CanPieceJump(newX, newY))
            {
                isChainJumping = true;
                selectedCoordinates = new Vector2Int(newX, newY);
                CalculateJumpsForPiece(newX, newY);
                ApplyHighlights();
                return; 
            }
        }

        CheckForKingPromotion(newX, newY);

        isChainJumping = false;
        selectedCoordinates = new Vector2Int(-1, -1);
        
        if (CheckWinAndLossConditions()) return;

        SwapTurn();
    }

    void CheckForKingPromotion(int x, int y)
    {
        if (pieceMatrix[x, y] == 1 && y == boardSize - 1) PromoteToKing(x, y, 3, new Color(0.8f, 0.8f, 1f));
        else if (pieceMatrix[x, y] == 2 && y == 0) PromoteToKing(x, y, 4, new Color(1f, 0.5f, 0.5f));
    }

    void PromoteToKing(int x, int y, int kingID, Color kingColor)
    {
        pieceMatrix[x, y] = kingID;
        foreach (Transform child in boardGrid[x, y].transform)
        {
            if (child.name.StartsWith("Piece_"))
            {
                child.GetComponent<Image>().color = kingColor;
                child.localScale = new Vector3(1.25f, 1.25f, 1f); 
            }
        }
    }

    void ExecuteMovePiece(int oldX, int oldY, int newX, int newY)
    {
        int movingPlayerID = pieceMatrix[oldX, oldY];
        pieceMatrix[oldX, oldY] = 0;
        pieceMatrix[newX, newY] = movingPlayerID;

        foreach (Transform child in boardGrid[oldX, oldY].transform)
        {
            if (child.name.StartsWith("Piece_"))
            {
                child.SetParent(boardGrid[newX, newY].transform, false);
                child.name = "Piece_" + newX + "_" + newY;
                break;
            }
        }
    }

    bool CheckWinAndLossConditions()
    {
        int nextPlayer = (activePlayer == 1) ? 2 : 1;
        int pieceCount = 0;
        int moveCount = 0;

        for (int y = 0; y < boardSize; y++)
        {
            for (int x = 0; x < boardSize; x++)
            {
                int val = pieceMatrix[x, y];
                bool isNextPlayerPiece = (nextPlayer == 1) ? (val == 1 || val == 3) : (val == 2 || val == 4);

                if (isNextPlayerPiece)
                {
                    pieceCount++;
                    
                    CalculateDiagonalMoves(x, y);
                    moveCount += availableMoves.Count;

                    CalculateJumpsForPiece(x, y);
                    moveCount += availableMoves.Count;
                }
            }
        }

        availableMoves.Clear();

        if (pieceCount == 0 || moveCount == 0)
        {
            isGameOver = true;
            string winner = (activePlayer == 1) ? "White" : "Red";
            if (turnText != null)
            {
                // Clean visual presentation for victory state
                turnText.text = "Alexander Sigolaev, AI-234 | Game over - " + winner + " wins!";
            }
            return true;
        }

        return false;
    }

    void SwapTurn()
    {
        activePlayer = (activePlayer == 1) ? 2 : 1;
        forcedJumpMode = CheckBoardForMandatoryJumps();
        UpdateTurnDisplay();
    }

    void ApplyHighlights() { foreach (Vector2Int c in availableMoves) boardGrid[c.x, c.y].GetComponent<Image>().color = highlightColor; }
    void ClearHighlightedMoves() { foreach (Vector2Int c in availableMoves) boardGrid[c.x, c.y].GetComponent<Image>().color = darkColor; availableMoves.Clear(); }
    bool IsCurrentPlayerPiece(int val) { return activePlayer == 1 ? (val == 1 || val == 3) : (val == 2 || val == 4); }
    bool IsOpponent(int val) { return activePlayer == 1 ? (val == 2 || val == 4) : (val == 1 || val == 3); }
    bool IsPlayerOne(int val) { return val == 1 || val == 3; }

    void UpdateTurnDisplay()
    {
        if (turnText != null)
        {
            // Sleek style upgrades for player team identities
            string team = (activePlayer == 1) ? "White" : "Red";
            string mode = forcedJumpMode ? " (Capture required)" : "";
            turnText.text = "Alexander Sigolaev, AI-234 | Turn: " + team + mode;
        }
    }
}