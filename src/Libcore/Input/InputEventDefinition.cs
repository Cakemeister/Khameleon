/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/

namespace Khameleon.LibCore.Input;

public sealed class InputEventDefinition
{
    public EventCode Action = EventCode.Unknown;
    public string Parameter = string.Empty;
    public List<InputBlock> InputCodes = [];
    public List<InputOperator> InputOperators = [];
    public bool Check(InputState inputState)
    {
        bool andStarted = false;
        InputOperator? lastOperator = null;

        for (int index = 0; index < InputCodes.Count; index++)
        {
            InputBlock inputBlock = InputCodes[index];
            InputOperator? nextOperator = index < InputOperators.Count ? InputOperators[index] : null;
            bool isPressed = inputBlock.Check(inputState);

            if (isPressed)
            {
                bool previousIsOr = lastOperator is null || lastOperator == InputOperator.Or;
                bool nextIsOr = nextOperator is null || nextOperator == InputOperator.Or;
                if (previousIsOr && nextIsOr)
                {
                    return true;
                }
            }

            if (isPressed && nextOperator == InputOperator.And)
            {
                if (lastOperator is null || lastOperator != InputOperator.And)
                {
                    andStarted = true;
                }
            }

            if (!isPressed && lastOperator == InputOperator.And)
            {
                andStarted = false;
            }

            if (isPressed && lastOperator == InputOperator.And)
            {
                bool isAndTail = nextOperator is null || nextOperator == InputOperator.Or;
                if (andStarted && isAndTail)
                {
                    return true;
                }
            }

            lastOperator = nextOperator;
        }

        return false;
    }

    public bool Check(InputIoType ioType, int index, InputState inputState)
    {
        bool andStarted = false;
        InputOperator? lastOperator = null;

        for (int inputIndex = 0; inputIndex < InputCodes.Count; inputIndex++)
        {
            InputBlock inputBlock = InputCodes[inputIndex];
            InputOperator? nextOperator = inputIndex < InputOperators.Count ? InputOperators[inputIndex] : null;
            bool matchesImmediateInput = inputBlock.Check(ioType, index);

            if (matchesImmediateInput)
            {
                bool previousIsOr = lastOperator is null || lastOperator == InputOperator.Or;
                bool nextIsOr = nextOperator is null || nextOperator == InputOperator.Or;
                if (previousIsOr && nextIsOr)
                {
                    return true;
                }
            }

            bool isPressed = inputBlock.Check(inputState);

            if (isPressed && nextOperator == InputOperator.And)
            {
                if (lastOperator is null || lastOperator != InputOperator.And)
                {
                    andStarted = true;
                }
            }

            if (!isPressed && lastOperator == InputOperator.And)
            {
                andStarted = false;
            }

            if (isPressed && lastOperator == InputOperator.And)
            {
                bool isAndTail = nextOperator is null || nextOperator == InputOperator.Or;
                if (andStarted && isAndTail)
                {
                    return true;
                }
            }

            lastOperator = nextOperator;
        }

        return false;
    }
}

