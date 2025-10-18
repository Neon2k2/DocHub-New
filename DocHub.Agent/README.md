# DocHub Agent - MCP-Based AI Assistant

A conversational AI agent that enables users to interact with DocHub functionality through natural language commands using the Model Context Protocol (MCP).

## Architecture

- **Python MCP Server**: Handles AI agent logic and DocHub API integration
- **React Chat UI**: Clean conversational interface for user interaction
- **Integration Layer**: Connects MCP server to existing DocHub.ER .NET APIs

## Quick Start

### Prerequisites
- Python 3.11+
- Node.js 18+
- DocHub.ER backend running on localhost:5000

### Setup

1. **Start MCP Server**:
   ```bash
   cd mcp-server
   python -m venv venv
   source venv/bin/activate  # On Windows: venv\Scripts\activate
   pip install -r requirements.txt
   python src/server.py
   ```

2. **Start React UI**:
   ```bash
   cd agent-ui
   npm install
   npm run dev
   ```

3. **Access the application**:
   - Open http://localhost:5173
   - Login with your DocHub credentials
   - Start chatting with the AI agent!

## Example Commands

- "Send experience letters to these employees" (with Excel file upload)
- "Generate offer letters for the new hires list"
- "Show me the email status for job ID 123"
- "Upload this template and create documents for all employees"

## Features

- Natural language processing for DocHub operations
- File upload support (Excel, Word templates, attachments)
- Real-time status updates
- JWT-based authentication
- Full DocHub functionality access

